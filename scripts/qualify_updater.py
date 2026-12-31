"""Exercise released patch helpers and candidate installers on disposable CI hosts.

This is an executable integration test, not a replacement for interactive
UAC/polkit qualification. It must never install packages on a developer host.
"""
import argparse
import contextlib
import hashlib
import json
import os
import platform
import plistlib
import re
import shutil
import signal
import subprocess
import sys
import tarfile
import tempfile
import time
import urllib.parse
import urllib.request
from pathlib import Path


REPOSITORY = "ATAC-Helicopter/VaultSync"
OFFICIAL_REPOSITORIES = (REPOSITORY, "FGLabs-dev/VaultSync")
APP_BUNDLE = "VaultSync.app"
HELPER_LOG = "patch-helper.log"
SENTINEL_NAME = "qualification-sentinel.txt"
SENTINEL_CONTENT = "user data must survive"
USER_DATA_PRESERVED = "external user data preserved"
INNO_BOOKKEEPING = re.compile(r"unins\d{3}\.(?:dat|exe|msg)", re.ASCII | re.IGNORECASE)
INSTALLER_MANIFEST = Path("updater-manifest/vaultsync-release-manifest.json")


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def verify_payload(root, manifest):
    root = root.resolve()
    for entry in manifest["files"]:
        path = (root / entry["path"]).resolve()
        if not path.is_relative_to(root):
            raise ValueError("Payload path escapes installation")
        if path.stat().st_size != entry["size"] or sha256(path) != entry["sha256"].lower():
            raise ValueError(f"Installed payload mismatch: {entry['path']}")


def snapshot(root):
    return {str(path.relative_to(root)): sha256(path)
            for path in root.rglob("*") if path.is_file()}


def download_base(version, name, destination):
    headers = {"User-Agent": "VaultSync-updater-qualification"}
    api_headers = dict(headers)
    if os.environ.get("GH_TOKEN"):
        api_headers["Authorization"] = "Bearer " + os.environ["GH_TOKEN"]
    request = urllib.request.Request(
        f"https://api.github.com/repos/{REPOSITORY}/releases/tags/v{version}",
        headers=api_headers)
    with urllib.request.urlopen(request, timeout=60) as response:
        release = json.load(response)
    matches = [asset for asset in release["assets"] if asset["name"] == name]
    if len(matches) != 1:
        raise ValueError("Expected exactly one released base asset")
    asset = matches[0]
    expected_urls = {
        f"https://github.com/{repository}/releases/download/v{version}/{urllib.parse.quote(name, safe='')}"
        for repository in OFFICIAL_REPOSITORIES
    }
    asset_url = asset["browser_download_url"]
    if asset_url not in expected_urls:
        raise ValueError("Unexpected base asset URL")
    digest = asset.get("digest", "")
    if not digest.startswith("sha256:") or len(digest) != 71:
        raise ValueError("Released base has no trusted GitHub SHA-256")
    request = urllib.request.Request(asset_url, headers=headers)
    with urllib.request.urlopen(request, timeout=120) as response, destination.open("wb") as output:
        shutil.copyfileobj(response, output)
    if destination.stat().st_size != asset["size"] or sha256(destination) != digest[7:]:
        raise ValueError("Released base failed integrity verification")


def install_windows(installer, destination, log):
    result = subprocess.run(
        [str(installer), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART",
         f"/DIR={destination}", f"/LOG={log.resolve()}"], timeout=180)
    if result.returncode != 0:
        raise RuntimeError(f"Windows installer failed: {result.returncode}")


def copy_dmg_bundle(package, mount, bundle):
    subprocess.run(["hdiutil", "attach", str(package), "-readonly", "-nobrowse",
                    "-mountpoint", str(mount)], check=True, timeout=120)
    try:
        # Ad-hoc signatures on non-Mach-O bundle members live in extended attributes.
        subprocess.run(["/usr/bin/ditto", str(mount / APP_BUNDLE), str(bundle)],
                       check=True, timeout=120)
    finally:
        subprocess.run(["hdiutil", "detach", str(mount)], check=True, timeout=60)


def prepare_base(root, version, system, suffix):
    install = root / "base-install"
    install.mkdir()
    if system == "Windows":
        package = root / "base-setup.exe"
        download_base(version, f"VaultSync-Setup-{version}.exe", package)
        install_windows(package, install, root / "base-install.log")
    elif system == "Linux":
        package = root / "base.tar.gz"
        download_base(version, f"VaultSync-{version}-{suffix}.tar.gz", package)
        with tarfile.open(package) as archive:
            archive.extractall(install, filter="data")
    else:
        package = root / "base.dmg"
        mount = root / "dmg-mount"
        download_base(version, f"VaultSync-{version}-{suffix}.dmg", package)
        install = install / APP_BUNDLE
        copy_dmg_bundle(package, mount, install)
    return install


def executable(root, system):
    if system == "Darwin":
        return root / "Contents/MacOS/VaultSync.UI"
    return root / ("VaultSync.UI.exe" if system == "Windows" else "VaultSync.UI")


def apply(helper, archive, manifest, install, env, wait_pid=None):
    args = [str(helper), "--apply-patch", str(archive), str(manifest), str(install),
            "--headless-patch"]
    if wait_pid is not None:
        args.append(f"--waitpid={wait_pid}")
    log_path = env.get("VAULTSYNC_QUALIFICATION_LOG")
    if log_path:
        with Path(log_path).open("ab") as output:
            return subprocess.Popen(args, env=env, stdout=output, stderr=output)
    return subprocess.Popen(args, env=env)


@contextlib.contextmanager
def qualification_workspace(evidence):
    with tempfile.TemporaryDirectory(prefix="vaultsync-updater-", dir=os.environ["RUNNER_TEMP"]) as temporary:
        root = Path(temporary)
        try:
            yield root
        finally:
            logs = list(root.rglob(HELPER_LOG))
            if os.environ.get("LOCALAPPDATA"):
                logs.append(Path(os.environ["LOCALAPPDATA"]) / "VaultSync/patch-runtime/patch-helper.log")
            logs.append(Path.home() / "Library/Application Support/VaultSync/patch-runtime/patch-helper.log")
            for index, log in enumerate(logs):
                if log.is_file():
                    shutil.copyfile(log, evidence / f"patch-helper-{index}.log")


def candidate_payload(args, system):
    suffix = {"Windows": "windows", "Linux":
              "linux-arm64" if platform.machine() in ("aarch64", "arm64") else "linux-x64", "Darwin":
              "macos-apple-silicon" if platform.machine() == "arm64" else "macos-intel"}[system]
    assets = args.assets.resolve()
    manifest_path = next(assets.rglob(f"vaultsync-patch-{suffix}.json"))
    archive = next(assets.rglob(f"vaultsync-patch-{suffix}.zip"))
    manifest = json.loads(manifest_path.read_text())
    if manifest["targetVersion"] != args.target or args.previous not in manifest["baseVersions"]:
        raise ValueError("Candidate patch identity or primary predecessor mismatch")
    if archive.stat().st_size != manifest["archiveSize"] or sha256(archive) != manifest["archiveSha256"].lower():
        raise ValueError("Candidate patch archive failed integrity verification")
    return suffix, manifest_path, archive, manifest


def reject_invalid_patches(root, helper, candidate, install, env, evidence, before):
    archive, manifest_path, manifest = candidate
    corrupt = root / "corrupt.zip"
    shutil.copyfile(archive, corrupt)
    with corrupt.open("r+b") as stream:
        stream.write(b"corrupted")
    rejected = apply(helper, corrupt, manifest_path, install, env)
    if rejected.wait(timeout=120) == 0 or snapshot(install) != before:
        raise RuntimeError("Corrupt patch was accepted or changed installed files")
    evidence["checks"].append("corrupt archive rejected without mutation")
    invalid = root / "wrong-base.json"
    invalid_manifest = dict(manifest, previousVersion="0.0.0", baseVersions=["0.0.0"])
    invalid.write_text(json.dumps(invalid_manifest))
    rejected = apply(helper, archive, invalid, install, env)
    if rejected.wait(timeout=120) == 0 or snapshot(install) != before:
        raise RuntimeError("Unlisted base was accepted or changed installed files")
    evidence["checks"].append("unlisted base rejected without mutation")


def apply_after_parent_exit(helper, archive, manifest_path, install, env, before):
    parent = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(60)"])
    process = None
    try:
        process = apply(helper, archive, manifest_path, install, env, parent.pid)
        time.sleep(2)
        if process.poll() is not None or snapshot(install) != before:
            raise RuntimeError(f"Helper did not wait for parent shutdown (exit={process.poll()}); see helper logs")
        parent.terminate()
        parent.wait(timeout=10)
        if process.wait(timeout=180) != 0:
            raise RuntimeError("Released helper failed candidate patch application")
    finally:
        for owned in (parent, process):
            if owned is not None and owned.poll() is None:
                owned.terminate()
                owned.wait(timeout=30)


def smoke_startup(install, system, env):
    command = [str(executable(install, system))]
    if system == "Linux":
        helper = Path(__file__).resolve().with_name("qualify_linux_startup.py")
        subprocess.run(["xvfb-run", "-a", "-e", "/dev/stderr", sys.executable, str(helper), *command],
                       env=env, check=True, timeout=120)
        return
    launched = subprocess.Popen(command, env=env, start_new_session=system != "Windows")
    try:
        time.sleep(8)
        if (code := launched.poll()) is not None:
            raise RuntimeError(f"{system} application exited during startup smoke test (exit={code})")
    finally:
        if launched.poll() is None:
            if system == "Windows":
                launched.terminate()
            else:
                os.killpg(launched.pid, signal.SIGTERM)
            launched.wait(timeout=30)


def qualify_installer(args, root, base, system, suffix, manifest, evidence):
    assets = args.assets.resolve()
    if system == "Windows":
        candidate = next(assets.rglob(f"VaultSync-Setup-{args.target}.exe"))
        install_windows(candidate, base, args.evidence / "candidate-install.log")
        verify_payload(base, manifest)
        evidence["checks"].append("candidate installer upgraded released Windows installation")
    elif system == "Linux":
        base_deb = root / "base.deb"
        download_base(args.previous, f"VaultSync-{args.previous}-{suffix}.deb", base_deb)
        candidate = next(assets.rglob(f"VaultSync-{args.target}-{suffix}.deb"))
        for package in (base_deb, candidate):
            subprocess.run(["sudo", "-n", "apt-get", "install", "--reinstall", "-y", str(package)],
                           check=True, timeout=180)
        verify_payload(Path("/opt/vaultsync"), manifest)
        evidence["checks"].append("candidate Debian package upgraded released Linux installation")


def qualify_macos_dmg(args):
    suffix = "macos-apple-silicon" if platform.machine() == "arm64" else "macos-intel"
    name = f"VaultSync-{args.target}-{suffix}.dmg"
    candidate = installer_asset(args, name)
    evidence = {"platform": "Darwin", "mode": "dmg", "architecture": platform.machine(),
                "previous": args.previous, "target": args.target, "archiveSha256": sha256(candidate),
                "assetName": candidate.name,
                "checks": []}
    with qualification_workspace(args.evidence) as root:
        install = prepare_base(root, args.previous, "Darwin", suffix)
        profile = root / "profile"
        profile.mkdir()
        profile_marker = profile / SENTINEL_NAME
        profile_marker.write_text(SENTINEL_CONTENT)
        env = dict(os.environ, VAULTSYNC_CONFIG_DIR=str(profile))
        env.pop("GH_TOKEN", None)
        smoke_startup(install, "Darwin", env)
        evidence["checks"].append("released application started")

        staged = root / APP_BUNDLE
        copy_dmg_bundle(candidate, root / "candidate-mount", staged)
        with (staged / "Contents" / "Info.plist").open("rb") as stream:
            if plistlib.load(stream).get("VaultSyncReleaseVersion") != args.target:
                raise ValueError("Candidate DMG bundle has the wrong release identity")
        subprocess.run(["codesign", "--verify", "--deep", "--strict", str(staged)],
                       check=True, timeout=60)
        previous = root / "previous.app"
        before = snapshot(install)
        install.rename(previous)
        try:
            staged.rename(install)
            smoke_startup(install, "Darwin", env)
        finally:
            if install.exists():
                install.rename(staged)
            previous.rename(install)
        if snapshot(install) != before:
            raise RuntimeError("Rollback changed the released app bundle")
        smoke_startup(install, "Darwin", env)
        if profile_marker.read_text() != SENTINEL_CONTENT:
            raise RuntimeError("DMG replacement or rollback changed user data sentinel")
        evidence["checks"].extend(["candidate DMG replaced the released bundle and started",
                                   "released app restored byte for byte and restarted",
                                   USER_DATA_PRESERVED])
    return evidence


def installer_asset(args, name):
    matches = [path for path in args.assets.resolve().rglob("*") if path.name == name]
    if len(matches) != 1 or not matches[0].is_file() or matches[0].is_symlink():
        raise ValueError(f"Expected one regular candidate asset: {name}")
    asset = matches[0]
    if getattr(args, "installer_only", False):
        if INSTALLER_MANIFEST.parent.is_symlink() or INSTALLER_MANIFEST.is_symlink() or not INSTALLER_MANIFEST.is_file():
            raise ValueError("Expected the canonical installer manifest as a regular workspace file")
        manifest = json.loads(INSTALLER_MANIFEST.read_text(encoding="utf-8-sig"))
        release = manifest["release"]
        if (manifest["schemaVersion"] != 1 or release["repository"] != REPOSITORY or release["channel"] != "stable"
                or release["version"] != args.target or release["tag"] != f"v{args.target}"
                or release["commit"] != args.source_commit
                or args.previous not in release["compatiblePredecessors"]):
            raise ValueError("Candidate release manifest identity or predecessor mismatch")
        entries = [entry for entry in manifest["assets"] if entry["name"] == name]
        if (len(entries) != 1 or asset.stat().st_size != entries[0]["sizeBytes"]
                or sha256(asset) != entries[0]["sha256"].lower()):
            raise ValueError(f"Candidate installer failed integrity verification: {name}")
    return asset


def windows_payload(root):
    return {name: digest for name, digest in snapshot(root).items()
            if not INNO_BOOKKEEPING.fullmatch(name)}


def uninstall_windows(install, log):
    uninstallers = list(install.glob("unins*.exe"))
    if len(uninstallers) != 1 or not uninstallers[0].is_file() or uninstallers[0].is_symlink():
        raise RuntimeError("Expected one uninstaller under the disposable installation")
    uninstaller = uninstallers[0]
    subprocess.run([str(uninstaller), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", f"/LOG={log.resolve()}"],
                   check=True, timeout=180)
    # Inno's temporary uninstaller removes the original executable after it returns.
    deadline = time.monotonic() + 30
    while uninstaller.exists():
        if time.monotonic() >= deadline:
            raise RuntimeError("Windows uninstaller did not finish removing its executable")
        time.sleep(0.1)


def qualify_windows_setup(args, root, candidate, env):
    install = prepare_base(root, args.previous, "Windows", "windows")
    smoke_startup(install, "Windows", env)
    before = windows_payload(install)
    install_windows(candidate, install, args.evidence / "upgrade-install.log")
    if before["VaultSync.UI.dll"] == sha256(install / "VaultSync.UI.dll"):
        raise RuntimeError("Windows setup did not replace the application assembly")
    smoke_startup(install, "Windows", env)
    uninstall_windows(install, args.evidence / "upgrade-uninstall.log")
    install_windows(root / "base-setup.exe", install, args.evidence / "rollback-install.log")
    if windows_payload(install) != before:
        raise RuntimeError("Windows rollback did not restore the released payload")
    smoke_startup(install, "Windows", env)
    uninstall_windows(install, args.evidence / "rollback-uninstall.log")


def install_debian(package, version, *, rollback=False):
    command = ["sudo", "-n", "apt-get", "install", "--reinstall", "-y"]
    if rollback:
        command.append("--allow-downgrades")
    subprocess.run([*command, str(package)], check=True, timeout=180)
    installed = subprocess.check_output(
        ["dpkg-query", "-W", "-f=${Version}", "vaultsync"], text=True, timeout=30).strip()
    if installed != version:
        raise RuntimeError(f"Unexpected installed VaultSync version: {installed}")


def qualify_debian(args, root, candidate, suffix, env):
    install = Path("/opt/vaultsync")
    if install.exists() or install.is_symlink():
        raise RuntimeError("Debian qualification requires an empty hosted runner installation")
    previous = root / "base.deb"
    download_base(args.previous, f"VaultSync-{args.previous}-{suffix}.deb", previous)
    install_debian(previous, args.previous)
    smoke_startup(install, "Linux", env)
    before = snapshot(install)
    install_debian(candidate, args.target)
    smoke_startup(install, "Linux", env)
    install_debian(previous, args.previous, rollback=True)
    if snapshot(install) != before:
        raise RuntimeError("Debian rollback did not restore the released payload")
    smoke_startup(install, "Linux", env)
    subprocess.run(["sudo", "-n", "apt-get", "remove", "-y", "vaultsync"], check=True, timeout=180)


def qualify_full_installer(args, system):
    if system == "Darwin":
        return qualify_macos_dmg(args)
    architecture = platform.machine()
    suffix = "linux-arm64" if architecture in ("aarch64", "arm64") else "linux-x64"
    name = (f"VaultSync-Setup-{args.target}.exe" if system == "Windows"
            else f"VaultSync-{args.target}-{suffix}.deb")
    candidate = installer_asset(args, name)
    with qualification_workspace(args.evidence) as root:
        profile = root / "profile"
        profile.mkdir()
        profile_marker = profile / SENTINEL_NAME
        profile_marker.write_text(SENTINEL_CONTENT)
        env = dict(os.environ, VAULTSYNC_CONFIG_DIR=str(profile),
                   XDG_CONFIG_HOME=str(root / "xdg-config"), XDG_DATA_HOME=str(root / "xdg-data"))
        for key in ("XDG_CONFIG_HOME", "XDG_DATA_HOME"):
            Path(env[key]).mkdir()
        if system == "Linux":
            runtime = root / "xdg-runtime"
            runtime.mkdir(mode=0o700)
            env["XDG_RUNTIME_DIR"] = str(runtime)
        env.pop("GH_TOKEN", None)
        if system == "Windows":
            qualify_windows_setup(args, root, candidate, env)
        else:
            qualify_debian(args, root, candidate, suffix, env)
        if profile_marker.read_text() != SENTINEL_CONTENT:
            raise RuntimeError("Installer upgrade or rollback changed the external user data")
    return {"platform": system, "mode": "installer", "architecture": architecture,
            "previous": args.previous, "target": args.target, "archiveSha256": sha256(candidate),
            "assetName": candidate.name,
            "checks": ["released installation started", "candidate installer upgraded and started",
                       "released payload restored and restarted", USER_DATA_PRESERVED]}


def qualify(args):
    if (os.environ.get("GITHUB_ACTIONS") != "true"
            or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"):
        raise RuntimeError("Executable qualification requires a disposable GitHub Actions host")
    system = platform.system()
    if system not in ("Windows", "Linux", "Darwin"):
        raise RuntimeError(f"Unsupported updater qualification system: {system}")
    dmg_only = getattr(args, "macos_dmg_only", False)
    installer_only = getattr(args, "installer_only", False)
    if dmg_only or installer_only:
        if dmg_only and system != "Darwin":
            raise RuntimeError("DMG upgrade qualification requires macOS")
        if installer_only and args.source_commit is None:
            raise ValueError("Installer qualification requires the source commit")
        args.evidence.mkdir(parents=True, exist_ok=True)
        evidence = qualify_full_installer(args, system)
        if installer_only:
            evidence["sourceCommit"] = args.source_commit
            evidence["rollbackVerified"] = True
        (args.evidence / "updater-qualification.json").write_text(json.dumps(evidence, indent=2) + "\n")
        print(json.dumps(evidence, indent=2))
        return
    suffix, manifest_path, archive, manifest = candidate_payload(args, system)
    evidence = qualify_patch(args, system, suffix, archive, manifest_path, manifest)
    (args.evidence / "updater-qualification.json").write_text(json.dumps(evidence, indent=2) + "\n")
    print(json.dumps(evidence, indent=2))


def qualify_patch(args, system, suffix, archive, manifest_path, manifest):
    args.evidence.mkdir(parents=True, exist_ok=True)
    evidence = {"platform": system, "previous": args.previous, "target": args.target,
                "archiveSha256": sha256(archive), "checks": []}
    with qualification_workspace(args.evidence) as root:
        base = prepare_base(root, args.previous, system, suffix)
        helper_root = root / "helper"
        shutil.copytree(base, helper_root, symlinks=True)
        install = root / "patch-install"
        shutil.copytree(base, install, symlinks=True)
        if system == "Darwin":
            renamed = root / "PatchInstall.app"
            install.rename(renamed)
            install = renamed
        helper = executable(helper_root, system)
        env = dict(os.environ, VAULTSYNC_CONFIG_DIR=str(root / "profile"),
                   XDG_CONFIG_HOME=str(root / "xdg-config"), XDG_DATA_HOME=str(root / "xdg-data"),
                   VAULTSYNC_QUALIFICATION_LOG=str(args.evidence.resolve() / "helper-output.log"))
        env.pop("GH_TOKEN", None)
        (root / "xdg-config").mkdir()
        (root / "xdg-data").mkdir()
        profile = root / "profile"
        profile.mkdir()
        profile_marker = profile / SENTINEL_NAME
        profile_marker.write_text(SENTINEL_CONTENT)
        before = snapshot(install)
        reject_invalid_patches(root, helper, (archive, manifest_path, manifest), install, env, evidence, before)
        apply_after_parent_exit(helper, archive, manifest_path, install, env, before)
        verify_payload(install, manifest)
        evidence["checks"].append("released helper waited for parent and installed every verified file")
        smoke_startup(install, system, env)
        evidence["checks"].append("updated application presented an owned visible X11 window"
                                  if system == "Linux" else "updated application started and remained running")
        if profile_marker.read_text() != SENTINEL_CONTENT:
            raise RuntimeError("Update changed user data sentinel")
        evidence["checks"].append(USER_DATA_PRESERVED)
        qualify_installer(args, root, base, system, suffix, manifest, evidence)
        for log in root.rglob(HELPER_LOG):
            shutil.copyfile(log, args.evidence / HELPER_LOG)
    return evidence


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, required=True)
    parser.add_argument("--previous", required=True)
    parser.add_argument("--target", required=True)
    parser.add_argument("--evidence", type=Path, required=True)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--macos-dmg-only", action="store_true")
    mode.add_argument("--installer-only", action="store_true")
    parser.add_argument("--source-commit")
    options = parser.parse_args(argv)
    try:
        qualify(options)
    except Exception as error:
        options.evidence.mkdir(parents=True, exist_ok=True)
        (options.evidence / "failure.json").write_text(json.dumps({"error": str(error)}, indent=2) + "\n")
        raise


if __name__ == "__main__":
    main()
