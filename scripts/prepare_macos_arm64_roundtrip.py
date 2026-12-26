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
MIB = 1024**2
ARCHIVE = "capture.tvm"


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
        digest = checked_read(path, before, component_limit(name), sha256)
        result[name] = {"bytes": before.st_size, "sha256": digest}
    return result


def component_limit(name):
    return 1024 * GIB if name == "disk.img" else 64 * MIB


def checked_read(path, before, limit, read):
    if not stat.S_ISREG(before.st_mode) or before.st_nlink != 1 or not 0 < before.st_size <= limit:
        raise Refused(f"Invalid lab component {path.name}.")
    with open(path, "rb", buffering=0, opener=no_follow) as stream:
        if stamp(os.fstat(stream.fileno())) != stamp(before):
            raise Refused(f"Lab component changed while opening {path.name}.")
        value = read(stream)
    if stamp(path.lstat()) != stamp(before):
        raise Refused(f"Lab component changed during read-back {path.name}.")
    return value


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


def new_output(output, separate_from):
    output = output.absolute()
    output = output.parent.resolve(strict=True) / output.name
    if (output.is_relative_to(separate_from) or separate_from.is_relative_to(output)
            or os.path.lexists(output)):
        raise Refused("Use a new output directory outside the input workspace.")
    return output


def require_space(output, required, disk_usage):
    usage = disk_usage(output.parent)
    reserve = max(20 * GIB, usage.total * 15 // 100)
    if usage.free < reserve + required:
        raise Refused("Insufficient space for the requested stage.")


def capture(source_home, source, output, run, disk_usage=shutil.disk_usage, *, roundtrip=False):
    source_home, source_dir = lab_source(source_home, source)
    output = new_output(output, source_home)
    stopped_mac(run, source_home, source)
    source_files = fingerprints(source_dir)
    component_bytes = sum(item["bytes"] for item in source_files.values())
    archive_limit = component_bytes + 64 * MIB
    require_space(output, archive_limit + (component_bytes if roundtrip else 0), disk_usage)
    output.mkdir(mode=0o700)
    archive = output / ARCHIVE
    stopped_mac(run, source_home, source)
    run(source_home, "export", source, str(archive))
    stopped_mac(run, source_home, source)
    if source_files != fingerprints(source_dir):
        raise Refused("Source components changed during capture.")
    archive_stat = archive.lstat()
    capture_hash = checked_read(archive, archive_stat, archive_limit, sha256)
    receipt = {"state": "archive-created", "capture_sha256": capture_hash,
               "capture_bytes": archive_stat.st_size, "components": source_files}
    write_receipt(output / "capture.json", receipt)
    return receipt


def write_receipt(path, receipt):
    with path.open("x", encoding="utf-8") as stream:
        json.dump(receipt, stream, indent=2)
        stream.write("\n")
        stream.flush()
        os.fsync(stream.fileno())


def read_receipt(path):
    return checked_read(path, path.lstat(), 8192, lambda stream: json.loads(stream.read(8193)))


def validate_capture(receipt):
    if (not isinstance(receipt, dict) or receipt.get("state") != "archive-created"
            or not is_digest(receipt.get("capture_sha256"))
            or type(receipt.get("capture_bytes")) is not int):
        raise Refused("A valid lab capture receipt is required.")
    components = receipt.get("components")
    if not isinstance(components, dict) or set(components) != set(COMPONENTS):
        raise Refused("The lab capture receipt has an invalid component set.")
    for name, item in components.items():
        if (not isinstance(item, dict) or type(item.get("bytes")) is not int
                or not 0 < item["bytes"] <= component_limit(name) or not is_digest(item.get("sha256"))):
            raise Refused("The lab capture receipt has an invalid component fingerprint.")
    return sum(item["bytes"] for item in components.values())


def is_digest(value):
    return isinstance(value, str) and re.fullmatch(r"[a-f0-9]{64}", value) is not None


def restore(capture_directory, output, run, disk_usage=shutil.disk_usage, *, roundtrip=False):
    capture_directory = capture_directory.resolve(strict=True)
    output = capture_directory if roundtrip else new_output(output, capture_directory)
    receipt = read_receipt(capture_directory / "capture.json")
    component_bytes = validate_capture(receipt)
    archive = capture_directory / ARCHIVE
    archive_stat = archive.lstat()
    if (archive_stat.st_size != receipt["capture_bytes"]
            or checked_read(archive, archive_stat, component_bytes + 64 * MIB, sha256) != receipt["capture_sha256"]):
        raise Refused("The archive differs from the lab capture receipt.")
    require_space(output, component_bytes, disk_usage)
    if not roundtrip:
        output.mkdir(mode=0o700)
    target_home = output / "restored-tart"
    target_home.mkdir(mode=0o700)
    run(target_home, "import", str(archive), TARGET)
    if stamp(archive.lstat()) != stamp(archive_stat):
        raise Refused("The lab capture archive changed during restore.")
    stopped_mac(run, target_home, TARGET)
    target_dir = target_home / "vms" / TARGET
    if target_dir.resolve(strict=True) != target_dir:
        raise Refused("The restored VM must be stored directly inside its isolated Tart home.")
    source_files = receipt["components"]
    if source_files != fingerprints(target_dir):
        raise Refused("Restored disk, boot state or platform configuration differs.")
    receipt = {"state": "restored-readback-verified", "boot_observed": False,
               "target": TARGET, "capture_sha256": receipt["capture_sha256"], "components": source_files}
    write_receipt(output / "receipt.json", receipt)
    return receipt


def prepare(source_home, source, output, run, disk_usage=shutil.disk_usage):
    capture(source_home, source, output, run, disk_usage, roundtrip=True)
    return restore(output, output, run, disk_usage, roundtrip=True)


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
    receipt = read_receipt(output / "receipt.json")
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
    parser.add_argument("--source-home", type=Path)
    parser.add_argument("--source")
    parser.add_argument("--output", type=Path, required=True)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--boot-restored", action="store_true", help="Open the restored guest in an isolated console.")
    modes.add_argument("--capture-only", action="store_true", help="Export the stopped lab guest without importing it.")
    modes.add_argument("--restore-from", type=Path, help="Import a trusted local capture into a new workspace.")
    args = parser.parse_args()
    if args.restore_from is None and (args.source_home is None or args.source is None):
        parser.error("--source-home and --source are required unless restoring from a capture")
    if args.restore_from is not None and (args.source_home is not None or args.source is not None):
        parser.error("--restore-from takes the capture directory in place of a source VM")
    if sys.platform != "darwin" or platform.machine() != "arm64":
        print(json.dumps({"state": "unsupported", "reason": "apple-silicon-macos-host-required"}))
        return 2
    try:
        if args.boot_restored:
            boot_restored(args.source_home, args.source, args.output, tart, launch_offline)
        elif args.capture_only:
            print(json.dumps(capture(args.source_home, args.source, args.output, tart)))
        elif args.restore_from is not None:
            print(json.dumps(restore(args.restore_from, args.output, tart)))
        else:
            print(json.dumps(prepare(args.source_home, args.source, args.output, tart)))
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"Apple Silicon lab preparation failed: {error}", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
