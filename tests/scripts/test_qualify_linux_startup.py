import importlib.util
from pathlib import Path
import tempfile
import unittest
from unittest import mock

spec = importlib.util.spec_from_file_location(
    "qualify_linux_startup", Path(__file__).resolve().parents[2] / "scripts/qualify_linux_startup.py")
smoke = importlib.util.module_from_spec(spec)
spec.loader.exec_module(smoke)


class LinuxStartupQualificationTests(unittest.TestCase):
    def test_qualification_refuses_launcher_outside_the_disposable_installation(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            temp = root / "runner-temp"
            profile = temp / "profile"
            profile.mkdir(parents=True)
            outside = root / "VaultSync.UI"
            outside.touch()
            env = {"GITHUB_ACTIONS": "true", "RUNNER_ENVIRONMENT": "github-hosted", "DISPLAY": ":99",
                   "RUNNER_TEMP": str(temp), "VAULTSYNC_CONFIG_DIR": str(profile)}
            with mock.patch.dict(smoke.os.environ, env), mock.patch.object(smoke.subprocess, "Popen") as launch:
                with self.assertRaisesRegex(ValueError, "disposable runner fixture"):
                    smoke.qualify(outside, 1)
                launch.assert_not_called()

    def test_no_window_is_not_success(self):
        with mock.patch.object(smoke, "xdotool", return_value=""):
            self.assertIsNone(smoke.owned_visible_window(10))

    def test_foreign_window_is_not_success(self):
        with mock.patch.object(smoke, "xdotool", side_effect=["42", "11"]), \
                mock.patch.object(smoke.os, "getpgid", return_value=20):
            self.assertIsNone(smoke.owned_visible_window(10))

    def test_malformed_or_disappeared_windows_are_ignored(self):
        for pid in ("", "invalid", "0"):
            with self.subTest(pid=pid), mock.patch.object(smoke, "xdotool", side_effect=["42", pid]):
                self.assertIsNone(smoke.owned_visible_window(10))
        with mock.patch.object(smoke, "xdotool", side_effect=["42", "11"]), \
                mock.patch.object(smoke.os, "getpgid", side_effect=ProcessLookupError):
            self.assertIsNone(smoke.owned_visible_window(10))

    def test_owned_visible_window_has_positive_dimensions(self):
        for geometry in ("WIDTH=0\nHEIGHT=700", "WIDTH=800", "WIDTH=bad\nHEIGHT=700"):
            with self.subTest(geometry=geometry), \
                    mock.patch.object(smoke, "xdotool", side_effect=["42", "11", "VaultSync", geometry]), \
                    mock.patch.object(smoke.os, "getpgid", return_value=10):
                self.assertIsNone(smoke.owned_visible_window(10))
        with mock.patch.object(smoke, "xdotool", side_effect=["42", "11", "VaultSync", "WIDTH=800\nHEIGHT=700"]), \
                mock.patch.object(smoke.os, "getpgid", return_value=10):
            self.assertEqual({"window": "42", "pid": 11, "width": 800, "height": 700, "title": "VaultSync"},
                             smoke.owned_visible_window(10))

    def test_each_canonical_localized_title_is_accepted(self):
        titles = smoke.main_window_titles()
        self.assertTrue({"VaultSync", "볼트싱크", "Sinkronisasi Vault"}.issubset(titles))
        for title in titles:
            with self.subTest(title=title), \
                    mock.patch.object(smoke, "xdotool",
                                      side_effect=["42", "11", title, "WIDTH=800\nHEIGHT=700"]), \
                    mock.patch.object(smoke.os, "getpgid", return_value=10):
                self.assertEqual(title, smoke.owned_visible_window(10)["title"])

    def test_owned_non_main_window_is_not_success(self):
        for title in ("", "VaultSync error", "Error", "Sinkronisasi Vault settings"):
            with self.subTest(title=title), \
                    mock.patch.object(smoke, "xdotool", side_effect=["42", "11", title]), \
                    mock.patch.object(smoke.os, "getpgid", return_value=10):
                self.assertIsNone(smoke.owned_visible_window(10))

    def test_living_process_without_window_times_out(self):
        process = mock.Mock(pid=10)
        process.poll.return_value = None
        with mock.patch.object(smoke, "owned_visible_window", return_value=None), \
                mock.patch.object(smoke.time, "monotonic", side_effect=[0, 0, 1, 2]), \
                mock.patch.object(smoke.time, "sleep"):
            with self.assertRaisesRegex(RuntimeError, "visible main window"):
                smoke.wait_for_window(process, 2)

    def test_exited_process_fails(self):
        process = mock.Mock(pid=10)
        process.poll.return_value = 1
        with self.assertRaisesRegex(RuntimeError, "exited"):
            smoke.wait_for_window(process, 2)

    def test_window_must_be_observed_twice(self):
        process = mock.Mock(pid=10)
        process.poll.return_value = None
        window = {"window": "42", "pid": 10, "width": 800, "height": 700}
        with mock.patch.object(smoke, "owned_visible_window", side_effect=[window, None, window, window]), \
                mock.patch.object(smoke.time, "monotonic", side_effect=[0, 0, 1, 2, 3, 3]), \
                mock.patch.object(smoke.time, "sleep"):
            self.assertEqual("42", smoke.wait_for_window(process, 10)["window"])


if __name__ == "__main__":
    unittest.main()
