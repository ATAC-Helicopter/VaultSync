#!/usr/bin/env python3
"""Read-only preflight for an external APFS recovery lab fixture."""

import argparse
import json
import plistlib
import re
import subprocess
import sys
from uuid import UUID
from xml.parsers.expat import ExpatError

WHOLE = re.compile(r"disk[0-9]{1,4}")
MAX_PLIST_BYTES = 1024 * 1024
SILICON_PARTITIONS = {"Apple_APFS_ISC", "Apple_APFS", "Apple_APFS_Recovery"}


class Refused(ValueError):
    pass


def require(condition, reason):
    if not condition:
        raise Refused(reason)


def records(value, name):
    result = value.get(name)
    require(isinstance(result, list) and len(result) <= 64
            and all(isinstance(item, dict) for item in result), "invalid-inventory")
    return result


def only(matches, reason):
    require(len(matches) == 1, reason)
    return matches[0]


def identity(value):
    require(isinstance(value, str), "invalid-apfs-identity")
    try:
        parsed = UUID(value)
    except ValueError as error:
        raise Refused("invalid-apfs-identity") from error
    require(parsed.int != 0 and str(parsed) == value.lower(), "invalid-apfs-identity")
    return parsed


def diskutil(*args):
    try:
        result = subprocess.run(
            ["/usr/sbin/diskutil", *args], check=True, stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, timeout=10,
        )
        require(0 < len(result.stdout) <= MAX_PLIST_BYTES, "invalid-inventory")
        value = plistlib.loads(result.stdout)
    except (OSError, subprocess.SubprocessError, ValueError, TypeError,
            OverflowError, RecursionError, ExpatError, plistlib.InvalidFileException) as error:
        raise Refused("diskutil-observation-failed") from error
    require(isinstance(value, dict), "invalid-inventory")
    return value


def whole_media(disk, observe):
    value = observe("info", "-plist", disk)
    require(value.get("DeviceIdentifier") == disk and value.get("WholeDisk") is True
            and value.get("Internal") is False, "whole-external-media-required")
    size, sector = value.get("TotalSize"), value.get("DeviceBlockSize")
    require(type(size) is int and size > 0 and type(sector) is int
            and sector in (512, 4096) and size % sector == 0, "invalid-media-geometry")
    return value, size, sector


def single_store_container(source, store, containers, *, virtual_fixture=False):
    require(isinstance(store, str) and re.fullmatch(source + r"s[1-9][0-9]{0,3}", store),
            "apfs-store-identity-mismatch")
    container = only([item for item in containers
                      if any(record.get("DeviceIdentifier") == store
                             for record in records(item, "PhysicalStores"))],
                     "single-apfs-container-required")
    stores = records(container, "PhysicalStores")
    require(len(stores) == 1 and stores[0].get("DeviceIdentifier") == store,
            "single-apfs-store-required")
    # Read-only virtual fixtures need topology evidence. The physical preflight
    # additionally requires diskutil to report both fields explicitly.
    require(container.get("Fusion", False if virtual_fixture else None) is False
            and container.get("DesignatedPhysicalStore", store if virtual_fixture else None) == store,
            "apfs-store-metadata-mismatch")
    require(isinstance(container.get("ContainerReference"), str)
            and WHOLE.fullmatch(container["ContainerReference"])
            and container["ContainerReference"] != source, "invalid-container-identity")
    return container


def source_container(source, partitions, observe, *, virtual_fixture=False):
    require(all(item.get("Content") in ("EFI", "Apple_APFS") for item in partitions)
            and sum(item.get("Content") == "EFI" for item in partitions) <= 1,
            "unexpected-source-partitions")
    partition = only([item for item in partitions if item.get("Content") == "Apple_APFS"],
                     "single-apfs-partition-required")
    containers = records(observe("apfs", "list", "-plist"), "Containers")
    return single_store_container(source, partition.get("DeviceIdentifier"), containers,
                                  virtual_fixture=virtual_fixture)


def unmounted_volume(reference, volume, observe):
    device = volume.get("DeviceIdentifier")
    require(isinstance(device, str) and re.fullmatch(reference + r"s[1-9][0-9]{0,3}", device),
            "unsupported-volume-layout")
    require(all(volume.get(key) is False for key in ("Encryption", "FileVault", "Locked")),
            "encrypted-or-unknown-apfs")
    info = observe("info", "-plist", device)
    require(info.get("DeviceIdentifier") == device
            and info.get("APFSContainerReference") == reference
            and info.get("MountPoint") == "", "source-volume-mounted-or-unknown")
    return device


def observe_silicon_source(source, target, boot, partitions, observe):
    require(len(partitions) == len(SILICON_PARTITIONS)
            and all(isinstance(item.get("Content"), str) for item in partitions)
            and {item["Content"] for item in partitions} == SILICON_PARTITIONS,
            "unexpected-source-partitions")
    containers = records(observe("apfs", "list", "-plist"), "Containers")
    by_content = {}
    for partition in partitions:
        container = single_store_container(source, partition.get("DeviceIdentifier"), containers)
        by_content[partition["Content"]] = container
    references = {container["ContainerReference"] for container in by_content.values()}
    require(len(references) == len(by_content) and target not in references
            and len({identity(container.get("APFSContainerUUID")) for container in by_content.values()})
            == len(by_content), "apfs-container-alias")
    require(boot not in references, "source-is-running-system")
    system = by_content.pop("Apple_APFS")
    for container in by_content.values():
        volumes = records(container, "Volumes")
        require(0 < len(volumes) <= 16, "unsupported-volume-count")
        devices = {unmounted_volume(container["ContainerReference"], volume, observe) for volume in volumes}
        require(len(devices) == len(volumes), "unsupported-volume-layout")
    return system, len(by_content)


def observe_volumes(container, boot, observe):
    reference = container["ContainerReference"]
    require(boot != reference, "source-is-running-system")
    volumes = records(container, "Volumes")
    require(0 < len(volumes) <= 16, "unsupported-volume-count")
    by_role = {}
    seen = set()
    for volume in volumes:
        device, roles = volume.get("DeviceIdentifier"), volume.get("Roles")
        require(isinstance(device, str) and re.fullmatch(reference + r"s[1-9][0-9]{0,3}", device)
                and device not in seen and isinstance(roles, list) and len(roles) == 1
                and roles[0] in ("System", "Data", "Preboot", "Recovery", "VM", "Update")
                and roles[0] not in by_role, "unsupported-volume-layout")
        require(all(volume.get(key) is False for key in ("Encryption", "FileVault", "Locked")),
                "encrypted-or-unknown-apfs")
        seen.add(device)
        by_role[roles[0]] = (device, identity(volume.get("APFSVolumeUUID")))
    require({"System", "Data", "Preboot", "Recovery"} <= by_role.keys(), "incomplete-system-container")
    group_container = only(records(observe("apfs", "listVolumeGroups", reference, "-plist"), "Containers"),
                           "system-group-missing")
    require(group_container.get("ContainerReference") == reference
            and identity(group_container.get("APFSContainerUUID")) == identity(container.get("APFSContainerUUID")),
            "system-group-container-mismatch")
    group = only(records(group_container, "VolumeGroups"), "single-system-group-required")
    members = records(group, "Volumes")
    require(len(members) == 2 and all(isinstance(item.get("Role"), str) for item in members)
            and {item["Role"]: (item.get("DeviceIdentifier"), identity(item.get("DiskUUID"))) for item in members}
            == {role: by_role[role] for role in ("System", "Data")}, "system-group-members-mismatch")
    for device, _ in by_role.values():
        info = observe("info", "-plist", device)
        require(info.get("DeviceIdentifier") == device
                and info.get("APFSContainerReference") == reference
                and info.get("MountPoint") == "", "source-volume-mounted-or-unknown")
    return len(volumes)


def inspect(source, target, observe, *, apple_silicon_layout=False):
    require(WHOLE.fullmatch(source) and WHOLE.fullmatch(target) and source != target,
            "distinct-whole-disk-identifiers-required")
    inventory = records(observe("list", "-plist", "external", "physical"), "AllDisksAndPartitions")
    source_entry = only([item for item in inventory if item.get("DeviceIdentifier") == source],
                        "source-not-external-physical")
    target_entry = only([item for item in inventory if item.get("DeviceIdentifier") == target],
                        "target-not-external-physical")
    source_media, source_bytes, sector = whole_media(source, observe)
    target_media, target_bytes, target_sector = whole_media(target, observe)
    require(source_media.get("Content") == "GUID_partition_scheme", "gpt-source-required")
    require(target_media.get("Content") == "" and target_entry.get("Partitions", []) == []
            and target_media.get("WritableMedia") is True, "blank-writable-target-required")
    require(target_bytes == source_bytes and target_sector == sector, "media-geometry-mismatch")
    boot = observe("info", "-plist", "/").get("APFSContainerReference")
    require(isinstance(boot, str) and WHOLE.fullmatch(boot), "running-system-container-unknown")
    partitions = records(source_entry, "Partitions")
    if apple_silicon_layout:
        container, auxiliary = observe_silicon_source(source, target, boot, partitions, observe)
    else:
        container = source_container(source, partitions, observe)
        require(container["ContainerReference"] != target, "target-aliases-source-container")
    volumes = observe_volumes(container, boot, observe)
    result = {"state": "lab-candidate-observed", "capacity_bytes": source_bytes,
              "logical_sector_bytes": sector, "apfs_volume_count": volumes}
    if apple_silicon_layout:
        result["apfs_auxiliary_container_count"] = auxiliary
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", required=True, help="External APFS fixture, for example disk4")
    parser.add_argument("--target", required=True, help="Separate blank external fixture, for example disk5")
    parser.add_argument("--apple-silicon-layout", action="store_true",
                        help="Require separate iBoot and recovery containers on the source fixture")
    args = parser.parse_args()
    if sys.platform != "darwin":
        print(json.dumps({"state": "unsupported", "reason": "macos-required"}))
        return 2
    try:
        print(json.dumps(inspect(args.source, args.target, diskutil, apple_silicon_layout=args.apple_silicon_layout)))
        return 0
    except Refused as error:
        print(json.dumps({"state": "refused", "reason": str(error)}))
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
