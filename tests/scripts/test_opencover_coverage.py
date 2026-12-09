import importlib.util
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
