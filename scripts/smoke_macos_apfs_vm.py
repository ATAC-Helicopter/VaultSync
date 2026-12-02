#!/usr/bin/env python3
"""Smoke test native APFS observation using only images owned by a macOS CI VM."""

import json
import os
import plistlib
import re
import subprocess
import sys
import tempfile
from pathlib import Path

from inspect_macos_apfs import Refused, diskutil, inspect, only, records, require, source_container

WHOLE_NODE = re.compile(r"/dev/(disk[0-9]{1,4})")


def hdiutil(*args):
    return subprocess.run(
        ["/usr/bin/hdiutil", *map(str, args)], check=True, timeout=45,
        stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
    ).stdout


def image_disk(path, partitioned, invoke):
    images = records(plistlib.loads(invoke("info", "-plist")), "images")
    owned = [item for item in images if item.get("image-path") == str(path)]
    if not owned:
        return None
    entities = records(only(owned, "ambiguous-image-attachment"), "system-entities")
    nodes = [node for entity in entities if isinstance(node := entity.get("dev-entry"), str)
             and WHOLE_NODE.fullmatch(node)
             and (not partitioned or entity.get("content-hint") == "GUID_partition_scheme")]
    return only(nodes, "ambiguous-image-device")


def expect_refusal(source, target, reason, observe):
    try:
        inspect(source, target, observe)
    except Refused as error:
        require(str(error) == reason, "unexpected-preflight-refusal")
        return
    raise Refused("preflight-admitted-virtual-image")


def smoke(workspace, invoke=hdiutil, observe=diskutil):
    source_path, target_path = workspace / "source.dmg", workspace / "target.dmg"
    invoke("create", "-size", "512m", "-layout", "GPTSPUD", "-fs", "APFS", source_path)
    invoke("create", "-size", "512m", "-layout", "NONE", target_path)
    cleanup_errors = []
    try:
        for path in (source_path, target_path):
            invoke("attach", "-nomount", "-readonly", path)
        source_node = image_disk(source_path, True, invoke)
        target_node = image_disk(target_path, False, invoke)
        require(source_node is not None and target_node is not None and source_node != target_node,
                "invalid-fixture-attachments")
        source, target = source_node.removeprefix("/dev/"), target_node.removeprefix("/dev/")
        source_entry = only([entry for entry in records(observe("list", "-plist", source), "AllDisksAndPartitions")
                             if entry.get("DeviceIdentifier") == source], "source-fixture-missing")
        container = source_container(source, records(source_entry, "Partitions"), observe, virtual_fixture=True)
        reference = container["ContainerReference"]
        groups = only(records(observe("apfs", "listVolumeGroups", reference, "-plist"), "Containers"),
                      "source-fixture-group-container-missing")
        require(groups.get("ContainerReference") == reference and records(groups, "VolumeGroups") == [],
                "unexpected-system-group-on-data-fixture")
        target_observation = observe("info", "-plist", target)
        require(target_observation.get("DeviceIdentifier") == target
                and target_observation.get("WholeDisk") is True, "target-fixture-missing")
        expect_refusal(source, target, "source-not-external-physical", observe)
        expect_refusal(target, source, "source-not-external-physical", observe)
    finally:
        for path, partitioned in ((target_path, False), (source_path, True)):
            try:
                device = image_disk(path, partitioned, invoke)
                if device is not None:
                    invoke("detach", device)
            except (Refused, subprocess.SubprocessError, OSError) as error:
                cleanup_errors.append(error)
        if cleanup_errors:
            raise Refused("fixture-detach-failed") from cleanup_errors[0]
    return {"state": "vm-apfs-observed", "virtual_source_refused": True,
            "virtual_target_refused_as_source": True, "system_volume_group": False}


def main():
    if sys.platform != "darwin" or os.environ.get("GITHUB_ACTIONS") != "true":
        print(json.dumps({"state": "unsupported", "reason": "macos-ci-vm-required"}))
        return 2
    with tempfile.TemporaryDirectory(prefix="vaultsync-apfs-vm-") as work:
        print(json.dumps(smoke(Path(work).resolve())))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
