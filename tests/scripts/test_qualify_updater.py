import argparse
import contextlib
import hashlib
import importlib.util
import io
import json
import os
import plistlib
import subprocess
import tempfile
import tarfile
import unittest
from pathlib import Path
from unittest import mock


spec = importlib.util.spec_from_file_location(
    "qualify_updater", Path(__file__).resolve().parents[2] / "scripts/qualify_updater.py")
qualify_updater = importlib.util.module_from_spec(spec)
spec.loader.exec_module(qualify_updater)


class UpdaterQualificationTests(unittest.TestCase):
    def test_cli_passes_explicit_asset_identity_to_qualification(self):
        with mock.patch.object(qualify_updater, "qualify") as qualify:
            qualify_updater.main(["--assets", "assets", "--previous", "1.8.8",
                                  "--target", "1.8.9", "--evidence", "evidence"])
            args = qualify.call_args.args[0]
            self.assertEqual("1.8.8", args.previous)
            self.assertEqual("1.8.9", args.target)
            self.assertEqual(Path("assets"), args.assets)

    def test_cli_preserves_failure_evidence_and_nonzero_exit(self):
        with tempfile.TemporaryDirectory() as temporary:
            evidence = Path(temporary) / "evidence"
            with mock.patch.object(qualify_updater, "qualify", side_effect=RuntimeError("qualification failed")):
                with self.assertRaisesRegex(RuntimeError, "qualification failed"):
                    qualify_updater.main(["--assets", "assets", "--previous", "1.8.8",
                                          "--target", "1.8.9", "--evidence", str(evidence)])
            self.assertEqual({"error": "qualification failed"}, json.loads((evidence / "failure.json").read_text()))

    def test_prepare_linux_base_extracts_verified_archive(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            def download(version, name, destination):
                with tarfile.open(destination, "w:gz") as archive:
                    data = b"released executable"
                    entry = tarfile.TarInfo("VaultSync.UI")
                    entry.size = len(data)
                    archive.addfile(entry, io.BytesIO(data))
            def extract(archive, destination, *, filter):
                self.assertEqual("data", filter)
                (destination / "VaultSync.UI").write_bytes(archive.extractfile("VaultSync.UI").read())
            with mock.patch.object(qualify_updater, "download_base", side_effect=download), \
                    mock.patch.object(tarfile.TarFile, "extractall", new=extract):
                installed = qualify_updater.prepare_base(root, "1.8.8", "Linux", "linux-x64")
            self.assertEqual(b"released executable", (installed / "VaultSync.UI").read_bytes())

    def test_prepare_windows_base_invokes_unattended_installer(self):
        with tempfile.TemporaryDirectory() as temporary:
            with mock.patch.object(qualify_updater, "download_base"), \
                    mock.patch.object(qualify_updater, "install_windows") as install:
                installed = qualify_updater.prepare_base(Path(temporary), "1.8.8", "Windows", "windows")
                self.assertTrue(installed.is_dir())
                self.assertEqual(installed, install.call_args.args[1])

    def test_prepare_macos_base_detaches_even_after_copy_failure(self):
        with tempfile.TemporaryDirectory() as temporary:
            failure = subprocess.CalledProcessError(1, "/usr/bin/ditto")
            with mock.patch.object(qualify_updater, "download_base"), \
                    mock.patch.object(qualify_updater.subprocess, "run",
                                      side_effect=[None, failure, None]) as run:
                with self.assertRaises(subprocess.CalledProcessError):
                    qualify_updater.prepare_base(Path(temporary), "1.8.8", "Darwin", "macos-intel")
                self.assertEqual("detach", run.call_args.args[0][1])

    def test_prepare_macos_base_returns_canonical_bundle(self):
        with tempfile.TemporaryDirectory() as temporary:
            with mock.patch.object(qualify_updater, "download_base"), \
                    mock.patch.object(qualify_updater.subprocess, "run") as run:
                installed = qualify_updater.prepare_base(Path(temporary), "1.8.8", "Darwin", "macos-intel")
                self.assertEqual("VaultSync.app", installed.name)
                mount = run.call_args_list[0].args[0][-1]
                self.assertEqual(
                    mock.call(["/usr/bin/ditto", str(Path(mount) / installed.name), str(installed)],
                              check=True, timeout=120),
                    run.call_args_list[1],
                )

    def test_macos_dmg_upgrade_checks_signature_before_replacement(self):
        for machine, suffix, failure in (("arm64", "macos-apple-silicon", None),
                                         ("x86_64", "macos-intel", "identity"),
                                         ("x86_64", "macos-intel", "signature")):
            with self.subTest(machine=machine, failure=failure), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary).resolve()
                assets = root / "assets"
                assets.mkdir()
                target = "1.9.0-beta.2"
                package = assets / f"VaultSync-{target}-{suffix}.dmg"
                package.write_bytes(b"candidate DMG")
                installed = root / "released.app"
                installed.mkdir()
                (installed / "previous").touch()

                def copy_bundle(source, mount, staged):
                    self.assertEqual(package, source)
                    contents = staged / "Contents"
                    contents.mkdir(parents=True)
                    version = "1.9.0-beta.1" if failure == "identity" else target
                    (contents / "Info.plist").write_bytes(plistlib.dumps({"VaultSyncReleaseVersion": version}))

                options = argparse.Namespace(assets=assets, previous="1.9.0-beta.1", target=target,
                                             evidence=root / "evidence", macos_dmg_only=True)
                signature_error = subprocess.CalledProcessError(1, "codesign") if failure == "signature" else None
                with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "true", "GH_TOKEN": "test-token",
                                                  "RUNNER_ENVIRONMENT": "github-hosted"}), \
                        mock.patch.object(qualify_updater.platform, "system", return_value="Darwin"), \
                        mock.patch.object(qualify_updater.platform, "machine", return_value=machine), \
                        mock.patch.object(qualify_updater, "qualification_workspace",
                                          return_value=contextlib.nullcontext(root)), \
                        mock.patch.object(qualify_updater, "prepare_base", return_value=installed), \
                        mock.patch.object(qualify_updater, "copy_dmg_bundle", side_effect=copy_bundle), \
                        mock.patch.object(qualify_updater, "smoke_startup") as startup, \
                        mock.patch.object(qualify_updater.subprocess, "run", side_effect=signature_error) as run, \
                        mock.patch("builtins.print"):
                    if failure:
                        error_type = ValueError if failure == "identity" else subprocess.CalledProcessError
                        with self.assertRaises(error_type):
                            qualify_updater.qualify(options)
                        self.assertTrue((installed / "previous").is_file())
                        self.assertEqual(1, startup.call_count)
                    else:
                        qualify_updater.qualify(options)
                        self.assertTrue((installed / "previous").is_file())
                        self.assertTrue((root / "VaultSync.app" / "Contents" / "Info.plist").is_file())
                        self.assertEqual(3, startup.call_count)
                        self.assertNotIn("GH_TOKEN", startup.call_args.args[2])
                        receipt = json.loads((options.evidence / "updater-qualification.json").read_text())
                        self.assertEqual("dmg", receipt["mode"])
                        self.assertIn("released app restored byte for byte and restarted", receipt["checks"])
                        self.assertIn("external user data preserved", receipt["checks"])
                    if failure == "identity":
                        run.assert_not_called()
                    else:
                        run.assert_called_once_with(
                            ["codesign", "--verify", "--deep", "--strict", str(root / "VaultSync.app")],
                            check=True, timeout=60,
                        )

    def test_logged_helper_does_not_inherit_api_token(self):
        with tempfile.TemporaryDirectory() as temporary:
            env = {"VAULTSYNC_QUALIFICATION_LOG": str(Path(temporary) / "helper.log")}
            with mock.patch.object(qualify_updater.subprocess, "Popen") as popen:
                qualify_updater.apply(Path("helper"), Path("patch"), Path("manifest"), Path("install"), env)
                self.assertEqual(env, popen.call_args.kwargs["env"])
                self.assertNotIn("GH_TOKEN", popen.call_args.kwargs["env"])

    def test_workspace_preserves_failure_logs(self):
        with tempfile.TemporaryDirectory() as temporary:
            evidence = Path(temporary) / "evidence"
            evidence.mkdir()
            with mock.patch.dict(os.environ, {"RUNNER_TEMP": temporary}), \
                    mock.patch.object(qualify_updater.Path, "home", return_value=Path(temporary)):
                with self.assertRaisesRegex(RuntimeError, "failed"):
                    with qualify_updater.qualification_workspace(evidence) as root:
                        (root / "patch-helper.log").write_text("failure detail")
                        raise RuntimeError("failed")
            self.assertEqual("failure detail", (evidence / "patch-helper-0.log").read_text())

    def test_refuses_to_install_on_developer_host(self):
        with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "false"}):
            with self.assertRaisesRegex(RuntimeError, "disposable"):
                qualify_updater.qualify(argparse.Namespace())

    def test_refuses_self_hosted_actions_runner(self):
        with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "true", "RUNNER_ENVIRONMENT": "self-hosted"}):
            with self.assertRaisesRegex(RuntimeError, "disposable"):
                qualify_updater.qualify(argparse.Namespace())

    def test_candidate_installer_requires_exact_manifest_identity_and_bytes(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            name = "VaultSync-Setup-1.9.0.exe"
            package = root / name
            package.write_bytes(b"candidate")
            manifest_path = root / "vaultsync-release-manifest.json"
            args = argparse.Namespace(assets=root, previous="1.8.11", target="1.9.0",
                                      source_commit="a" * 40, installer_only=True)
            manifest = {"schemaVersion": 1, "release": {"repository": qualify_updater.REPOSITORY, "channel": "stable",
                        "version": args.target, "tag": "v1.9.0", "commit": args.source_commit,
                        "compatiblePredecessors": [args.previous]}, "assets": [{
                            "name": name, "sizeBytes": package.stat().st_size,
                            "sha256": qualify_updater.sha256(package)}]}
            manifest_path.write_text(json.dumps(manifest))
            with mock.patch.object(qualify_updater, "INSTALLER_MANIFEST", manifest_path):
                self.assertEqual(package.resolve(), qualify_updater.installer_asset(args, name))
                args.source_commit = "b" * 40
                with self.assertRaisesRegex(ValueError, "identity"):
                    qualify_updater.installer_asset(args, name)
                args.source_commit = "a" * 40
                package.write_bytes(b"modified!")
                with self.assertRaisesRegex(ValueError, "integrity"):
                    qualify_updater.installer_asset(args, name)
                manifest_path.unlink()
                with self.assertRaisesRegex(ValueError, "regular workspace file"):
                    qualify_updater.installer_asset(args, name)

    def test_candidate_installer_name_is_matched_literally(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "candidate.exe").touch()
            args = argparse.Namespace(assets=root)
            with self.assertRaisesRegex(ValueError, "Expected one regular candidate asset"):
                qualify_updater.installer_asset(args, "*.exe")

    def test_windows_full_installer_restarts_both_versions_and_restores_payload(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            install = root / "install"
            install.mkdir()
            assembly = install / "VaultSync.UI.dll"
            assembly.write_bytes(b"released")
            candidate = root / "candidate.exe"
            args = argparse.Namespace(previous="1.8.11", evidence=root)

            def setup(package, destination, log):
                self.assertEqual(install, destination)
                assembly.write_bytes(b"candidate" if package == candidate else b"released")

            with mock.patch.object(qualify_updater, "prepare_base", return_value=install), \
                    mock.patch.object(qualify_updater, "install_windows", side_effect=setup), \
                    mock.patch.object(qualify_updater, "uninstall_windows") as uninstall, \
                    mock.patch.object(qualify_updater, "smoke_startup") as startup:
                qualify_updater.qualify_windows_setup(args, root, candidate, {})
            self.assertEqual(3, startup.call_count)
            self.assertEqual(2, uninstall.call_count)
            self.assertEqual(b"released", assembly.read_bytes())

    def test_windows_payload_ignores_renumbered_inno_bookkeeping_at_install_root(self):
        with tempfile.TemporaryDirectory() as temporary:
            install = Path(temporary)
            for name in ("unins000.dat", "unins001.exe", "Unins123.msg", "VaultSync.UI.dll"):
                (install / name).touch()
            tools = install / "tools"
            tools.mkdir()
            (tools / "unins002.exe").touch()
            self.assertEqual({"VaultSync.UI.dll", str(Path("tools") / "unins002.exe")},
                             set(qualify_updater.windows_payload(install)))

    def test_windows_uninstaller_uses_an_absolute_log_path(self):
        with tempfile.TemporaryDirectory() as temporary:
            install = Path(temporary)
            uninstaller = install / "unins001.exe"
            uninstaller.touch()
            log = Path("evidence") / "uninstall.log"
            with mock.patch.object(qualify_updater.subprocess, "run", side_effect=lambda *a, **kw: uninstaller.unlink()) as run:
                qualify_updater.uninstall_windows(install, log)
            self.assertIn(f"/LOG={log.resolve()}", run.call_args.args[0])

    def test_debian_downgrade_requires_explicit_rollback_and_checks_installed_version(self):
        package = Path("previous.deb")
        with mock.patch.object(qualify_updater.subprocess, "run") as install, \
                mock.patch.object(qualify_updater.subprocess, "check_output", return_value="1.8.11"):
            qualify_updater.install_debian(package, "1.8.11")
            self.assertNotIn("--allow-downgrades", install.call_args.args[0])
            qualify_updater.install_debian(package, "1.8.11", rollback=True)
            self.assertIn("--allow-downgrades", install.call_args.args[0])
            with self.assertRaisesRegex(RuntimeError, "Unexpected installed"):
                qualify_updater.install_debian(package, "1.9.0")

    def test_full_installer_dispatch_binds_receipt_to_verified_source(self):
        for system, name, method in (
            ("Windows", "VaultSync-Setup-1.9.0.exe", "qualify_windows_setup"),
            ("Linux", "VaultSync-1.9.0-linux-arm64.deb", "qualify_debian"),
        ):
            with self.subTest(system=system), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                package = root / name
                package.write_bytes(b"installer")
                evidence = root / "evidence"
                args = argparse.Namespace(assets=root, previous="1.8.11", target="1.9.0", evidence=evidence,
                                          installer_only=True, source_commit="a" * 40)
                with mock.patch.dict(os.environ, {"GITHUB_ACTIONS": "true", "RUNNER_ENVIRONMENT": "github-hosted",
                                                 "GH_TOKEN": "test-token"}), \
                        mock.patch.object(qualify_updater.platform, "system", return_value=system), \
                        mock.patch.object(qualify_updater.platform, "machine", return_value="arm64"), \
                        mock.patch.object(qualify_updater, "installer_asset", return_value=package) as asset, \
                        mock.patch.object(qualify_updater, "qualification_workspace",
                                          return_value=contextlib.nullcontext(root)), \
                        mock.patch.object(qualify_updater, method) as qualify, mock.patch("builtins.print"):
                    qualify_updater.qualify(args)
                asset.assert_called_once_with(args, name)
                self.assertNotIn("GH_TOKEN", qualify.call_args.args[-1])
                receipt = json.loads((evidence / "updater-qualification.json").read_text())
                self.assertEqual(args.source_commit, receipt["sourceCommit"])
                self.assertIn("released payload restored and restarted", receipt["checks"])

    def test_full_payload_verification_detects_tampering(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            payload = root / "app.dll"
            payload.write_bytes(b"application")
            manifest = {"files": [{"path": "app.dll", "size": payload.stat().st_size,
                                    "sha256": qualify_updater.sha256(payload).upper()}]}
            qualify_updater.verify_payload(root, manifest)
            payload.write_bytes(b"tampered")
            with self.assertRaisesRegex(ValueError, "mismatch"):
                qualify_updater.verify_payload(root, manifest)

    def test_payload_cannot_escape_installation(self):
        with tempfile.TemporaryDirectory() as temporary:
            with self.assertRaisesRegex(ValueError, "escapes"):
                qualify_updater.verify_payload(Path(temporary), {"files": [{"path": "../outside"}]})

    def test_snapshot_detects_file_addition_and_removal(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.assertEqual({}, qualify_updater.snapshot(root))
            payload = root / "app.dll"
            payload.write_bytes(b"application")
            self.assertEqual({"app.dll": qualify_updater.sha256(payload)},
                             qualify_updater.snapshot(root))
            payload.unlink()
            self.assertEqual({}, qualify_updater.snapshot(root))

    @mock.patch.object(qualify_updater.subprocess, "run")
    def test_windows_installer_failure_is_not_success(self, run):
        run.return_value.returncode = 5
        with self.assertRaisesRegex(RuntimeError, "installer failed"):
            qualify_updater.install_windows(Path("setup.exe"), Path("install"), Path("install.log"))
        self.assertIn("/NORESTART", run.call_args.args[0])

    @mock.patch.object(qualify_updater.subprocess, "Popen")
    def test_real_helper_invocation_keeps_paths_as_separate_arguments(self, popen):
        qualify_updater.apply(Path("helper path"), Path("archive path"), Path("manifest path"),
                              Path("install path"), {}, 42)
        self.assertEqual(["helper path", "--apply-patch", "archive path", "manifest path",
                          "install path", "--headless-patch", "--waitpid=42"],
                         popen.call_args.args[0])

    def test_released_asset_download_requires_matching_github_digest(self):
        payload = b"released package"
        asset = {"name": "package.exe", "size": len(payload),
                 "digest": "sha256:" + hashlib.sha256(payload).hexdigest(),
                 "browser_download_url":
                 "https://github.com/ATAC-Helicopter/VaultSync/releases/download/v1.8.8/package.exe"}
        with tempfile.TemporaryDirectory() as temporary:
            target = Path(temporary) / "package.exe"
            for downloaded, succeeds in ((payload, True), (b"tampered", False)):
                with mock.patch.object(qualify_updater.urllib.request, "urlopen", side_effect=[
                        io.BytesIO(json.dumps({"assets": [asset]}).encode()), io.BytesIO(downloaded)]):
                    if succeeds:
                        qualify_updater.download_base("1.8.8", "package.exe", target)
                        self.assertEqual(payload, target.read_bytes())
                    else:
                        with self.assertRaisesRegex(ValueError, "integrity"):
                            qualify_updater.download_base("1.8.8", "package.exe", target)

    def test_released_base_accepts_both_exact_official_owners(self):
        payload = b"released package"
        with tempfile.TemporaryDirectory() as temporary:
            target = Path(temporary) / "package.exe"
            for owner in ("ATAC-Helicopter", "FGLabs-dev"):
                with self.subTest(owner=owner):
                    url = f"https://github.com/{owner}/VaultSync/releases/download/v1.8.10/package.exe"
                    asset = {"name": "package.exe", "size": len(payload),
                             "digest": "sha256:" + hashlib.sha256(payload).hexdigest(),
                             "browser_download_url": url}
                    with mock.patch.object(qualify_updater.urllib.request, "urlopen", side_effect=[
                            io.BytesIO(json.dumps({"assets": [asset]}).encode()),
                            io.BytesIO(payload)]) as open_url:
                        qualify_updater.download_base("1.8.10", "package.exe", target)
                        self.assertEqual(payload, target.read_bytes())
                        self.assertEqual(url, open_url.call_args_list[1].args[0].full_url)

    def test_released_base_rejects_wrong_owner_tag_name_or_ambiguous_asset(self):
        valid_url = "https://github.com/FGLabs-dev/VaultSync/releases/download/v1.8.10/package.exe"
        asset = {"name": "package.exe", "size": 1, "digest": "sha256:" + "a" * 64,
                 "browser_download_url": valid_url}
        invalid_urls = (
            valid_url.replace("FGLabs-dev", "other"),
            valid_url.replace("VaultSync/", "VaultSync-copy/"),
            valid_url.replace("v1.8.10", "v1.8.9"),
            valid_url.replace("package.exe", "different.exe"),
            valid_url + "?unexpected=1",
        )
        with tempfile.TemporaryDirectory() as temporary:
            target = Path(temporary) / "package.exe"
            cases = [[dict(asset, browser_download_url=url)] for url in invalid_urls]
            cases.extend([[], [asset, asset]])
            for assets in cases:
                with self.subTest(assets=assets), mock.patch.object(
                        qualify_updater.urllib.request, "urlopen",
                        return_value=io.BytesIO(json.dumps({"assets": assets}).encode())) as open_url:
                    with self.assertRaises(ValueError):
                        qualify_updater.download_base("1.8.10", "package.exe", target)
                    self.assertEqual(1, open_url.call_count)
                    self.assertFalse(target.exists())

    def test_qualification_orchestration_on_each_native_host(self):
        for system in ("Windows", "Linux", "Darwin"):
            with self.subTest(system=system), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                assets = root / "assets"
                assets.mkdir()
                suffix = {"Windows": "windows", "Linux": "linux-x64",
                          "Darwin": "macos-apple-silicon"}[system]
                payload = b"candidate archive"
                (assets / f"vaultsync-patch-{suffix}.zip").write_bytes(payload)
                manifest = {"targetVersion": "1.8.9", "baseVersions": ["1.8.8"],
                            "archiveSize": len(payload), "files": [],
                            "archiveSha256": hashlib.sha256(payload).hexdigest().upper()}
                (assets / f"vaultsync-patch-{suffix}.json").write_text(json.dumps(manifest))
                (assets / "VaultSync-Setup-1.8.9.exe").touch()
                (assets / "VaultSync-1.8.9-linux-x64.deb").touch()

                def prepare_base(test_root, *unused):
                    base = test_root / "Base.app"
                    base.mkdir()
                    (base / "app.dll").write_bytes(b"old application")
                    return base

                rejected = mock.Mock()
                rejected.wait.return_value = 1
                installed = mock.Mock()
                installed.wait.return_value = 0
                installed.poll.return_value = None
                parent = mock.Mock(pid=42)
                parent.poll.return_value = 0
                running = mock.Mock(pid=123)
                running.poll.return_value = None
                with contextlib.ExitStack() as stack:
                    stack.enter_context(mock.patch.dict(os.environ,
                        {"GITHUB_ACTIONS": "true", "RUNNER_ENVIRONMENT": "github-hosted",
                         "RUNNER_TEMP": temporary}))
                    stack.enter_context(mock.patch.object(qualify_updater.platform, "system", return_value=system))
                    stack.enter_context(mock.patch.object(qualify_updater.platform, "machine",
                                                          return_value="arm64" if system == "Darwin" else "x86_64"))
                    stack.enter_context(mock.patch.object(qualify_updater, "prepare_base", side_effect=prepare_base))
                    stack.enter_context(mock.patch.object(qualify_updater, "download_base"))
                    stack.enter_context(mock.patch.object(qualify_updater, "snapshot", return_value={}))
                    stack.enter_context(mock.patch.object(qualify_updater, "verify_payload"))
                    stack.enter_context(mock.patch.object(qualify_updater, "apply", side_effect=[rejected, rejected, installed]))
                    stack.enter_context(mock.patch.object(qualify_updater.subprocess, "Popen", side_effect=[parent, running]))
                    stack.enter_context(mock.patch.object(qualify_updater.subprocess, "run", return_value=mock.Mock(returncode=0)))
                    stack.enter_context(mock.patch.object(qualify_updater.time, "sleep"))
                    # Windows has no killpg; this fixture also simulates Unix hosts.
                    stack.enter_context(mock.patch.object(qualify_updater.os, "killpg", create=True))
                    stack.enter_context(mock.patch("builtins.print"))
                    options = argparse.Namespace(assets=assets, previous="1.8.8", target="1.8.9",
                                                 evidence=root / "evidence")
                    qualify_updater.qualify(options)
                result = json.loads((options.evidence / "updater-qualification.json").read_text())
                self.assertEqual(system, result["platform"])
                self.assertIn("external user data preserved", result["checks"])
                self.assertGreaterEqual(len(result["checks"]), 5)
