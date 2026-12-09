import contextlib
import importlib.util
import io
import runpy
import sys
from unittest import mock
import tempfile
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location(
    'validate_opencover_coverage',
    Path(__file__).resolve().parents[2] / 'scripts' / 'validate_opencover_coverage.py',
)
VALIDATOR = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(VALIDATOR)


def module(name, visits=1, fileid='1'):
    return f'''<Module><ModulePath>/build/{name}.dll</ModulePath>
    <Files><File uid="1" fullPath="/repo/src/{name}/Example.cs"/></Files>
    <Classes><Class><Methods><Method><SequencePoints>
    <SequencePoint vc="{visits}" sl="1" fileid="{fileid}"/>
    </SequencePoints></Method></Methods></Class></Classes></Module>'''


def report(modules, visited=2):
    return f'''<CoverageSession><Summary numSequencePoints="2"
    visitedSequencePoints="{visited}"/><Modules>{modules}</Modules></CoverageSession>'''


class OpenCoverTests(unittest.TestCase):
    def validate(self, xml):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'coverage.xml'
            path.write_text(xml, encoding='utf-8')
            VALIDATOR.validate(path)

    def test_authored_product_points(self):
        self.validate(report(module('VaultSync.Core') + module('VaultSync.RecoveryController')))

    def test_rejects_empty_summary(self):
        with self.assertRaises(ValueError):
            self.validate(report('', visited=0))

    def test_rejects_unvisited_recovery_controller(self):
        with self.assertRaises(ValueError):
            self.validate(report(module('VaultSync.Core') + module('VaultSync.RecoveryController', 0)))

    def test_rejects_test_assembly_and_unmapped_points(self):
        with self.assertRaises(ValueError):
            self.validate(report(module('VaultSync.Core.Tests') + module('VaultSync.RecoveryController')))
        with self.assertRaises(ValueError):
            self.validate(report(module('VaultSync.Core', fileid='9') + module('VaultSync.RecoveryController')))

    def test_rejects_microsoft_report(self):
        with self.assertRaises(ValueError):
            self.validate('<results/>')

    def test_missing_summary_and_invalid_totals(self):
        for xml in ('<CoverageSession/>', report('', visited=3)):
            with self.subTest(xml=xml), self.assertRaises(ValueError):
                self.validate(xml)

    def test_main_success_and_usage(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'coverage.xml'
            path.write_text(report(module('VaultSync.Core') + module('VaultSync.RecoveryController')),
                            encoding='utf-8')
            with contextlib.redirect_stdout(io.StringIO()) as output:
                self.assertEqual(0, VALIDATOR.main([str(path)]))
            self.assertIn('OpenCover: 2/2', output.getvalue())
        with contextlib.redirect_stderr(io.StringIO()) as error:
            self.assertEqual(2, VALIDATOR.main([]))
        self.assertIn('Usage:', error.getvalue())

    def test_main_rejects_missing_malformed_and_empty_reports(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / 'coverage.xml'
            for xml in (None, '<broken', report('', visited=0)):
                with self.subTest(xml=xml):
                    if xml is not None:
                        path.write_text(xml, encoding='utf-8')
                    with contextlib.redirect_stderr(io.StringIO()) as error:
                        self.assertEqual(1, VALIDATOR.main([str(path)]))
                    self.assertIn('OpenCover refused:', error.getvalue())

    def test_command_entrypoint(self):
        with mock.patch.object(sys, 'argv', [str(SPEC.origin)]):
            with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as exit:
                runpy.run_path(SPEC.origin, run_name='__main__')
        self.assertEqual(2, exit.exception.code)

    def test_rejects_non_source_and_invalid_line(self):
        for core in (module('VaultSync.Core').replace('Example.cs', 'Example.axaml'),
                     module('VaultSync.Core').replace('sl="1"', 'sl="0"'),
                     module('VaultSync.Core').replace('/repo/src/VaultSync.Core/', '/repo/other/')):
            with self.subTest(core=core), self.assertRaises(ValueError):
                self.validate(report(core + module('VaultSync.RecoveryController')))
