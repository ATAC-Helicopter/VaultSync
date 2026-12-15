"""Disposable hosted runner qualification. Never accepts an existing volume or share."""
import hashlib
import json
import os
from pathlib import Path
import platform
import sqlite3
import subprocess
import tempfile
import uuid
from contextlib import closing, contextmanager

DLL = Path("src/VaultSync.CLI/bin/Release/net10.0/VaultSync.CLI.dll").resolve()
SYSTEM = platform.system()


def run(*args, **kwargs):
    return subprocess.run(args, check=True, timeout=90, **kwargs)


def powershell(script, **env):
    run("pwsh", "-NoProfile", "-NonInteractive", "-Command",
        "$ErrorActionPreference='Stop'; " + script, env={**os.environ, **env})


@contextmanager
def volume(base):
    media = base / "media"
    media.mkdir()
    alias = base / "alias"
    if SYSTEM == "Linux":
        def attach():
            run("sudo", "-n", "mount", "--bind", backing, media)

        def detach():
            run("sudo", "-n", "umount", media)

        backing = base / "backing"
        backing.mkdir()
        alias.mkdir()
        attach()
        try:
            run("sudo", "-n", "mount", "--bind", backing, alias)
            try:
                yield media, alias, detach, attach
            finally:
                run("sudo", "-n", "umount", alias)
        finally:
            if any(line.split()[4] == str(media) for line in Path("/proc/self/mountinfo").read_text().splitlines()):
                detach()
    elif SYSTEM == "Windows":
        name = "VaultSync" + uuid.uuid4().hex
        unc = Path(rf"\\localhost\{name}")

        def attach():
            powershell("New-SmbShare -Name $env:VS_SHARE -Path $env:VS_MEDIA "
                       "-FullAccess ([Security.Principal.WindowsIdentity]::GetCurrent().Name) | Out-Null",
                       VS_SHARE=name, VS_MEDIA=str(media))

        def detach():
            powershell("Remove-SmbShare -Name $env:VS_SHARE -Force", VS_SHARE=name)

        powershell("New-Item -ItemType Junction -Path $env:VS_ALIAS -Target $env:VS_MEDIA | Out-Null",
                   VS_ALIAS=str(alias), VS_MEDIA=str(media))
        attach()
        try:
            yield unc, alias, detach, attach
        finally:
            powershell("if (Get-SmbShare -Name $env:VS_SHARE -ErrorAction SilentlyContinue) "
                       "{ Remove-SmbShare -Name $env:VS_SHARE -Force }", VS_SHARE=name)
            alias.rmdir()
    elif SYSTEM == "Darwin":
        image = base / "fixture.dmg"
        run("hdiutil", "create", "-size", "128m", "-fs", "APFS", "-volname", "VaultSyncFixture", image)

        def attach():
            media.mkdir(exist_ok=True)
            run("hdiutil", "attach", "-nobrowse", "-mountpoint", media, image)

        def detach():
            run("hdiutil", "detach", media)

        attach()
        try:
            alias.symlink_to(media, target_is_directory=True)
            yield media, alias, detach, attach
        finally:
            if os.path.ismount(media):
                detach()
    else:
        raise RuntimeError("Unsupported runner")


def qualify(base):
    config = base / "config"
    db = config / "vaultsync.db"
    env = {**os.environ, "VAULTSYNC_CONFIG_DIR": str(config)}

    def cli(*args, reject=False):
        result = subprocess.run(["dotnet", DLL, *args], env=env, timeout=60, text=True, capture_output=True)
        if (result.returncode != 0) != reject:
            raise RuntimeError(f"{args[0]} returned {result.returncode}: {result.stderr} {result.stdout}")
        return result.stdout

    def hashes():
        with closing(sqlite3.connect(db)) as connection:
            return connection.execute("SELECT lower(hash_sha256) FROM files ORDER BY id").fetchall()

    with volume(base) as (media, alias, detach, attach):
        source = media / "Projects" / "Game"
        source.mkdir(parents=True)
        payload = b"VaultSync disposable project locations fixture v1\n"
        (source / "source.txt").write_bytes(payload)
        digest = hashlib.sha256(payload).hexdigest()
        cli("roots", "add", media / "Projects", "--name", "Primary")
        # A Windows junction is a local alias. SMB IDs need not equal local IDs.
        if SYSTEM == "Windows":
            cli("roots", "add", base / "media" / "Projects", "--name", "Local")
        cli("roots", "add", alias / "Projects", "--name", "Alias")
        found = json.loads(cli("projects", "discover", "--json"))
        if not found or any(entry["Name"] != "Game" for entry in found):
            raise RuntimeError("Unexpected discovery results")
        if len(found) not in ([1, 2] if SYSTEM == "Windows" else [1]):
            raise RuntimeError("Alias count mismatch")
        cli("add-project", "Game", source)
        cli("snapshot", "Game", "--quiet")
        if hashes() != [(digest,)]:
            raise RuntimeError("Snapshot hash mismatch")
        print(SYSTEM, "source verified", digest, flush=True)
        subprocess.run(["dotnet", "test", "tests/VaultSync.Core.Tests", "-c", "Release", "-m:1",
                        "--filter", "FullyQualifiedName~ProjectLocationRecoveryTests"],
                       check=True, timeout=600, env={**os.environ, "VAULTSYNC_LOCATION_FIXTURE": str(source)})
        detach()
        cli("snapshot", "Game", "--quiet", reject=True)
        if hashes() != [(digest,)]:
            raise RuntimeError("Offline attempt changed history")
        attach()
        if (source / "source.txt").read_bytes() != payload:
            raise RuntimeError("Unexpected volume content")
        cli("snapshot", "Game", "--quiet")
        source.rename(source.parent / "Original")
        source.mkdir()
        cli("snapshot", "Game", "--quiet", reject=True)
        if hashes() != [(digest,), (digest,)]:
            raise RuntimeError("Unexpected history after replacement")
        print(SYSTEM, "disconnect blocked, reconnect verified, replacement blocked", flush=True)


if __name__ == "__main__":
    if os.getenv("GITHUB_ACTIONS") != "true" or os.getenv("RUNNER_ENVIRONMENT") != "github-hosted":
        raise SystemExit("Requires a disposable GitHub-hosted runner")
    with tempfile.TemporaryDirectory(dir=os.environ["RUNNER_TEMP"]) as temp:
        qualify(Path(temp))
