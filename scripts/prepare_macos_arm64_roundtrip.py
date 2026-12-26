#!/usr/bin/env python3
"""Capture and independently read back a stopped disposable Apple Silicon Tart guest."""

import argparse
import hashlib
import json
import os
import platform
import re
import shutil
import socket
import stat
import subprocess
import sys
from pathlib import Path

COMPONENTS = ("disk.img", "nvram.bin", "config.json")
NON_STANDALONE = ("state.vzvmsave", "overlay.asif", "manifest.json")
TARGET = "restored-arm64"
GIB = 1024**3


class Refused(ValueError):
    pass


def sha256(stream):
    digest = hashlib.sha256()
    for chunk in iter(lambda: stream.read(1024 * 1024), b""):
        digest.update(chunk)
    return digest.hexdigest()


def fingerprints(directory):
    if directory.is_symlink() or not directory.is_dir():
        raise Refused("A standalone lab VM directory is required.")
    if any(os.path.lexists(directory / name) for name in NON_STANDALONE):
        raise Refused("Suspended or layered VMs are outside this test.")
    result = {}
    for name in COMPONENTS:
        path = directory / name
        before = path.lstat()
        limit = 1024 * GIB if name == "disk.img" else 64 * 1024**2
        if not stat.S_ISREG(before.st_mode) or before.st_nlink != 1 or not 0 < before.st_size <= limit:
            raise Refused(f"Invalid lab component {name}.")
        with open(path, "rb", buffering=0, opener=no_follow) as stream:
            if stamp(os.fstat(stream.fileno())) != stamp(before):
                raise Refused(f"Lab component changed while opening {name}.")
            digest = sha256(stream)
        if stamp(path.lstat()) != stamp(before):
            raise Refused(f"Lab component changed during read-back {name}.")
        result[name] = {"bytes": before.st_size, "sha256": digest}
    return result


def no_follow(path, flags):
    return os.open(path, flags | os.O_NOFOLLOW)


def stamp(info):
    return info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns, info.st_ctime_ns


def stopped_mac(run, home, name):
    info = json.loads(run(home, "get", name, "--format", "json"))
    if (info.get("OS"), info.get("State"), info.get("Running"), info.get("DiskFormat")) != (
        "darwin", "stopped", False, "raw"
    ):
        raise Refused("A stopped standalone raw-disk macOS lab guest is required.")


def lab_source(source_home, source):
    if not re.fullmatch(r"vaultsync-lab-[a-z0-9-]{1,48}", source):
        raise Refused("Use a disposable VM named vaultsync-lab-… in an isolated Tart home.")
    source_home = source_home.resolve(strict=True)
    source_dir = source_home / "vms" / source
    if source_dir.resolve(strict=True) != source_dir:
        raise Refused("The lab VM must be stored directly inside its isolated Tart home.")
    return source_home, source_dir


def prepare(source_home, source, output, run, disk_usage=shutil.disk_usage):
    source_home, source_dir = lab_source(source_home, source)
    output = output.absolute()
    parent = output.parent.resolve(strict=True)
    output = parent / output.name
    if output.is_relative_to(source_home) or source_home.is_relative_to(output) or os.path.lexists(output):
        raise Refused("Use a new output directory outside the source Tart home.")
    stopped_mac(run, source_home, source)
    source_files = fingerprints(source_dir)
    usage = disk_usage(parent)
    reserve = max(20 * GIB, usage.total * 15 // 100)
    if usage.free < reserve + 2 * sum(item["bytes"] for item in source_files.values()):
        raise Refused("Insufficient space for an independent capture and restored VM.")
    output.mkdir(mode=0o700)
    target_home = output / "restored-tart"
    target_home.mkdir(mode=0o700)
    archive = output / "capture.tvm"
    stopped_mac(run, source_home, source)
    run(source_home, "export", source, str(archive))
    stopped_mac(run, source_home, source)
    if source_files != fingerprints(source_dir):
        raise Refused("Source components changed during capture.")
    with open(archive, "rb", opener=no_follow) as stream:
        capture_hash = sha256(stream)
    run(target_home, "import", str(archive), TARGET)
    stopped_mac(run, target_home, TARGET)
    if source_files != fingerprints(target_home / "vms" / TARGET):
        raise Refused("Restored disk, boot state or platform configuration differs.")
    receipt = {"state": "restored-readback-verified", "boot_observed": False,
               "target": TARGET, "capture_sha256": capture_hash, "components": source_files}
    (output / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")
    return receipt


def boot_restored(source_home, source, output, run, launch):
    source_home, source_dir = lab_source(source_home, source)
    output = output.absolute()
    output = output.parent.resolve(strict=True) / output.name
    if (output.resolve(strict=True) != output or output.is_relative_to(source_home)
            or source_home.is_relative_to(output)):
        raise Refused("Use the independent round-trip output directory.")
    target_home = output / "restored-tart"
    target_dir = target_home / "vms" / TARGET
    if target_dir.resolve(strict=True) != target_dir:
        raise Refused("The restored VM must be stored directly inside its isolated Tart home.")
    receipt_path = output / "receipt.json"
    info = receipt_path.lstat()
    if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or not 0 < info.st_size <= 8192:
        raise Refused("A regular round-trip read-back receipt is required.")
    with open(receipt_path, "rb", opener=no_follow) as stream:
        if stamp(os.fstat(stream.fileno())) != stamp(info):
            raise Refused("The round-trip receipt changed while opening it.")
        receipt = json.loads(stream.read(8193))
    if (not isinstance(receipt, dict) or receipt.get("state") != "restored-readback-verified"
            or receipt.get("target") != TARGET or receipt.get("boot_observed") is not False):
        raise Refused("A verified round-trip receipt is required.")
    stopped_mac(run, source_home, source)
    stopped_mac(run, target_home, TARGET)
    if receipt.get("components") != fingerprints(source_dir):
        raise Refused("Source components differ from the round-trip receipt.")
    if receipt["components"] != fingerprints(target_dir):
        raise Refused("Restored components differ from the round-trip receipt.")
    stopped_mac(run, source_home, source)
    stopped_mac(run, target_home, TARGET)
    launch(target_home)


def launch_offline(home):
    # Tart receives one end of a datagram socket. Its peer stays local and has no packet relay.
    guest, peer = socket.socketpair(socket.AF_UNIX, socket.SOCK_DGRAM)
    with guest, peer:
        fd = guest.fileno()
        subprocess.run(
            ["tart", "run", TARGET, "--net-fd", str(fd), "--no-clipboard", "--no-audio", "--no-usb-accessories"],
            env=os.environ | {"TART_HOME": str(home)}, stdin=subprocess.DEVNULL,
            pass_fds=(fd,), check=True, timeout=30 * 60,
        )


def tart(home, *args):
    return subprocess.run(
        ["tart", *args], env=os.environ | {"TART_HOME": str(home)}, stdin=subprocess.DEVNULL,
        capture_output=True, text=True, check=True, timeout=30 if args[0] == "get" else 4 * 60 * 60,
    ).stdout


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-home", type=Path, required=True)
    parser.add_argument("--source", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--boot-restored", action="store_true", help="Open the restored guest in an isolated console.")
    args = parser.parse_args()
    if sys.platform != "darwin" or platform.machine() != "arm64":
        print(json.dumps({"state": "unsupported", "reason": "apple-silicon-macos-host-required"}))
        return 2
    try:
        if args.boot_restored:
            boot_restored(args.source_home, args.source, args.output, tart, launch_offline)
        else:
            print(json.dumps(prepare(args.source_home, args.source, args.output, tart)))
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"Apple Silicon lab preparation failed: {error}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
