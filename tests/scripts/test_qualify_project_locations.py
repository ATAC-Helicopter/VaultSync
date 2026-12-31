import hashlib
import io
import os
import runpy
import sqlite3
import subprocess
import tempfile
import unittest
from contextlib import closing, contextmanager, redirect_stdout
from pathlib import Path
from unittest import mock

from scripts import qualify_project_locations as lab


class VolumeLifecycleTests(unittest.TestCase):
    def test_linux_releases_both_owned_bind_mounts_after_failure(self):
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            media, alias, backing = (base / name for name in ("media", "alias", "backing"))
            mountinfo = f"1 0 1:1 / {media} rw - ext4 /fake rw"
            with (mock.patch.object(lab, "SYSTEM", "Linux"),
                  mock.patch.object(lab, "run") as run,
                  mock.patch.object(Path, "read_text", return_value=mountinfo)):
                with self.assertRaisesRegex(ValueError, "fixture failure"):
                    with lab.volume(base) as (actual, alias_path, detach, attach):
                        self.assertEqual((actual, alias_path), (media, alias))
                        detach()
                        attach()
                        raise ValueError("fixture failure")
            self.assertEqual(run.call_args_list, [
                mock.call("sudo", "-n", "mount", "--bind", backing, media),
                mock.call("sudo", "-n", "mount", "--bind", backing, alias),
                mock.call("sudo", "-n", "umount", media),
                mock.call("sudo", "-n", "mount", "--bind", backing, media),
                mock.call("sudo", "-n", "umount", alias),
                mock.call("sudo", "-n", "umount", media),
            ])

    def test_windows_uses_one_disposable_share_and_cleans_up_its_alias(self):
        def run(*args, env):
            if "New-Item -ItemType Junction" in args[-1]:
                Path(env["VS_ALIAS"]).mkdir()

        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            with (mock.patch.object(lab, "SYSTEM", "Windows"),
                  mock.patch.object(lab, "run", side_effect=run) as command):
                with lab.volume(base) as (media, alias, detach, attach):
                    self.assertTrue(str(media).startswith(r"\\localhost\VaultSync"))
                    self.assertTrue(alias.is_dir())
                    detach()
                    attach()
                self.assertFalse(alias.exists())
            share_calls = command.call_args_list[1:]
            names = {call.kwargs["env"]["VS_SHARE"] for call in share_calls}
            self.assertEqual(len(names), 1)
            self.assertTrue(str(media).endswith(names.pop()))
            self.assertIn("New-SmbShare", share_calls[0].args[-1])
            self.assertIn("Remove-SmbShare", share_calls[1].args[-1])
            self.assertIn("New-SmbShare", share_calls[2].args[-1])
            self.assertIn("Get-SmbShare", share_calls[3].args[-1])
            self.assertIn("Remove-SmbShare", share_calls[3].args[-1])

    def test_macos_remounts_the_same_image_and_detaches_on_exit(self):
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            image, media = base / "fixture.dmg", base / "media"
            with (mock.patch.object(lab, "SYSTEM", "Darwin"),
                  mock.patch.object(lab, "run") as run,
                  mock.patch.object(Path, "symlink_to") as link,
                  mock.patch.object(os.path, "ismount", return_value=True)):
                with lab.volume(base) as (mount, _, detach, attach):
                    self.assertEqual(mount, media)
                    detach()
                    attach()
            link.assert_called_once_with(media, target_is_directory=True)
            self.assertEqual(run.call_args_list, [
                mock.call("hdiutil", "create", "-size", "128m", "-fs", "APFS", "-volname", "VaultSyncFixture", image),
                mock.call("hdiutil", "attach", "-nobrowse", "-mountpoint", media, image),
                mock.call("hdiutil", "detach", media),
                mock.call("hdiutil", "attach", "-nobrowse", "-mountpoint", media, image),
                mock.call("hdiutil", "detach", media),
            ])

    def test_privileged_commands_are_bounded_and_workflow_refuses_other_runners(self):
        with mock.patch.object(subprocess, "run") as command:
            lab.run("fixture", "arg")
            command.assert_called_once_with(("fixture", "arg"), check=True, timeout=90)
        with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "true", "RUNNER_ENVIRONMENT": "self-hosted"}):
            with self.assertRaisesRegex(SystemExit, "GitHub-hosted runner"):
                runpy.run_path(lab.__file__, run_name="__main__")


class QualificationProtocolTests(unittest.TestCase):
    def run_protocol(self, system, invalid_step=None):
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            media = base / "media"
            alias = base / "alias"
            source = media / "Projects" / "Game"
            database = base / "config" / "vaultsync.db"
            phases = []

            @contextmanager
            def fixture_volume(actual_base):
                self.assertEqual(actual_base, base)
                offline = base / "detached"
                yield media, alias, lambda: media.rename(offline), lambda: offline.rename(media)

            def cli(argv, **kwargs):
                command = argv[1] if argv[1] == "test" else argv[2]
                if command == "test":
                    self.assertEqual(kwargs["env"]["VAULTSYNC_LOCATION_FIXTURE"], str(source))
                    self.assertTrue(kwargs["check"])
                elif command == "add-project":
                    self.assertEqual(Path(kwargs["env"]["VAULTSYNC_CONFIG_DIR"]), database.parent)
                    database.parent.mkdir()
                    with closing(sqlite3.connect(database)) as connection, connection:
                        connection.execute("CREATE TABLE files(id INTEGER PRIMARY KEY, hash_sha256 TEXT)")
                elif command == "projects":
                    output = '[{"Name":"Game"}]' if invalid_step != "discovery" else '[{"Name":"Wrong"}]'
                    return subprocess.CompletedProcess(argv, 0, stdout=output, stderr="")
                elif command == "snapshot":
                    source_file = source / "source.txt"
                    available = source_file.is_file()
                    phases.append(available)
                    if available or invalid_step == "offline-write":
                        digest = hashlib.sha256(source_file.read_bytes()).hexdigest() if available else "bad hash"
                        with closing(sqlite3.connect(database)) as connection, connection:
                            connection.execute("INSERT INTO files(hash_sha256) VALUES (?)", (digest,))
                    return subprocess.CompletedProcess(argv, 0 if available else 2, stdout="", stderr="")

                return subprocess.CompletedProcess(argv, 0, stdout="", stderr="")

            with (redirect_stdout(io.StringIO()) as report,
                  mock.patch.object(lab, "SYSTEM", system),
                  mock.patch.object(lab, "volume", fixture_volume),
                  mock.patch.object(subprocess, "run", side_effect=cli) as invocations):
                lab.qualify(base)
                self.assertIn("disconnect blocked, reconnect verified, replacement blocked", report.getvalue())
                self.assertEqual(phases, [True, False, True, False])
                root_registrations = [entry.args[0][4] for entry in invocations.call_args_list
                                      if entry.args[0][2:4] == ["roots", "add"]]
                expected = [media / "Projects", alias / "Projects"]
                if system == "Windows":
                    expected.insert(1, base / "media" / "Projects")
                self.assertEqual(root_registrations, expected)
                self.assertTrue((source.parent / "Original" / "source.txt").is_file())

    def test_protocol_preserves_history_across_detach_and_replacement(self):
        for system in ("Linux", "Windows"):
            with self.subTest(system=system):
                self.run_protocol(system)

    def test_protocol_refuses_wrong_discovery_or_a_write_while_detached(self):
        for step, error in (("discovery", "Unexpected discovery results"),
                            ("offline-write", "Offline attempt changed history")):
            with self.subTest(step=step):
                with self.assertRaisesRegex(RuntimeError, error):
                    self.run_protocol("Linux", step)
