import contextlib
import io
import json
import plistlib
import subprocess
import sys
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
import inspect_macos_apfs as apfs


INVENTORY = ("list", "-plist", "external", "physical")
SOURCE = ("info", "-plist", "disk4")
TARGET = ("info", "-plist", "disk5")
BOOT = ("info", "-plist", "/")
CONTAINER = ("apfs", "list", "-plist")
GROUP = ("apfs", "listVolumeGroups", "disk7", "-plist")
CAPACITY = 8 * 1024**3


def fixture():
    volumes = [{"DeviceIdentifier": f"disk7s{i}", "Roles": [role],
                "APFSVolumeUUID": f"20343bc0-9175-4187-b45d-ac1c5805b1a{i}",
                "Encryption": False, "FileVault": False, "Locked": False, "Name": "private fixture name"}
               for i, role in enumerate(("System", "Data", "Preboot", "Recovery"), 1)]
    media = {"WholeDisk": True, "Internal": False, "TotalSize": CAPACITY, "DeviceBlockSize": 512}
    container = {"ContainerReference": "disk7", "APFSContainerUUID": "8fd8a21b-15a4-43c1-ba40-17b39caac1bf",
                 "Fusion": False, "PhysicalStores": [{"DeviceIdentifier": "disk4s2"}],
                 "DesignatedPhysicalStore": "disk4s2"}
    return {
        INVENTORY: {"AllDisksAndPartitions": [
            {"DeviceIdentifier": "disk4", "Partitions": [{"DeviceIdentifier": "disk4s1", "Content": "EFI"},
                                                         {"DeviceIdentifier": "disk4s2", "Content": "Apple_APFS"}]},
            {"DeviceIdentifier": "disk5"}]},
        SOURCE: dict(media, DeviceIdentifier="disk4", Content="GUID_partition_scheme"),
        TARGET: dict(media, DeviceIdentifier="disk5", Content="", WritableMedia=True),
        BOOT: {"APFSContainerReference": "disk3"},
        CONTAINER: {"Containers": [dict(container, Volumes=volumes),
                                   {"PhysicalStores": [{"DeviceIdentifier": "disk0s2"}]}]},
        GROUP: {"Containers": [dict(container, VolumeGroups=[{"Volumes": [
            {"DeviceIdentifier": volume["DeviceIdentifier"], "DiskUUID": volume["APFSVolumeUUID"],
             "Role": volume["Roles"][0]} for volume in volumes[:2]]}])]},
        **{("info", "-plist", volume["DeviceIdentifier"]):
           {"DeviceIdentifier": volume["DeviceIdentifier"], "APFSContainerReference": "disk7", "MountPoint": ""}
           for volume in volumes},
    }


def silicon_fixture():
    data = fixture()
    partitions = data[INVENTORY]["AllDisksAndPartitions"][0]["Partitions"]
    partitions[0]["Content"] = "Apple_APFS_ISC"
    partitions.append({"DeviceIdentifier": "disk4s3", "Content": "Apple_APFS_Recovery"})
    for partition, reference, uuid in [
        ("disk4s1", "disk8", "00000000-1111-2222-3333-444444444444"),
        ("disk4s3", "disk9", "00000000-1111-2222-3333-555555555555"),
    ]:
        device = reference + "s1"
        data[CONTAINER]["Containers"].append({
            "PhysicalStores": [{"DeviceIdentifier": partition}], "DesignatedPhysicalStore": partition,
            "ContainerReference": reference, "APFSContainerUUID": uuid, "Fusion": False,
            "Volumes": [{"DeviceIdentifier": device, "Encryption": False, "FileVault": False, "Locked": False}],
        })
        data["info", "-plist", device] = {
            "DeviceIdentifier": device, "APFSContainerReference": reference, "MountPoint": "",
        }
    return data


class MacosApfsInspectionTests(unittest.TestCase):
    def test_default_route_is_read_only_and_emits_only_coarse_evidence(self):
        data = fixture()
        with mock.patch.object(apfs.subprocess, "run") as invoke:
            invoke.side_effect = lambda command, **_: subprocess.CompletedProcess(
                command, 0, stdout=plistlib.dumps(data[tuple(command[1:])]))
            result = apfs.inspect("disk4", "disk5", apfs.diskutil)
        self.assertEqual({"state": "lab-candidate-observed", "capacity_bytes": CAPACITY,
                          "logical_sector_bytes": 512, "apfs_volume_count": 4}, result)
        for call in invoke.call_args_list:
            command = call.args[0]
            self.assertEqual("/usr/sbin/diskutil", command[0])
            self.assertIn(tuple(command[1:]), data)
            self.assertEqual(10, call.kwargs["timeout"])

    def test_rejects_non_whole_or_same_disk_before_observation(self):
        for source, target in [("disk4", "disk4"), ("disk4s2", "disk5"), ("-plist", "disk5"),
                               ("/dev/disk4", "disk5"), ("disk4", "disk5\n")]:
            with self.subTest(source=source, target=target):
                observe = mock.Mock()
                with self.assertRaisesRegex(apfs.Refused, "distinct-whole"):
                    apfs.inspect(source, target, observe)
                observe.assert_not_called()

    def test_rejects_mismatched_or_incomplete_native_observations(self):
        cases = [
            (lambda d: d[INVENTORY]["AllDisksAndPartitions"].pop(), "target-not-external-physical"),
            (lambda d: d[SOURCE].update(Internal=True), "whole-external-media-required"),
            (lambda d: d[CONTAINER]["Containers"][0].pop("Fusion"), "apfs-store-metadata-mismatch"),
            (lambda d: d[CONTAINER]["Containers"][0].pop("DesignatedPhysicalStore"), "apfs-store-metadata-mismatch"),
            (lambda d: d[TARGET].update(Content="GUID_partition_scheme"), "blank-writable-target-required"),
            (lambda d: d[TARGET].update(DeviceBlockSize=4096), "media-geometry-mismatch"),
            (lambda d: d[BOOT].clear(), "running-system-container-unknown"),
            (lambda d: d[BOOT].update(APFSContainerReference="disk7"), "source-is-running-system"),
            (lambda d: d[CONTAINER]["Containers"][0]["PhysicalStores"].append({"DeviceIdentifier": "disk6s2"}),
             "single-apfs-store-required"),
            (lambda d: d[CONTAINER]["Containers"][0]["Volumes"][0].update(FileVault=True),
             "encrypted-or-unknown-apfs"),
            (lambda d: d[CONTAINER]["Containers"][0]["Volumes"].pop(), "incomplete-system-container"),
            (lambda d: d[GROUP]["Containers"][0]["VolumeGroups"][0]["Volumes"][0].update(DeviceIdentifier="disk7s2"),
             "system-group-members-mismatch"),
            (lambda d: d[GROUP]["Containers"][0]["VolumeGroups"][0]["Volumes"][0].update(
                DiskUUID="9de093c8-2701-44a0-9241-67d5bc12e313"), "system-group-members-mismatch"),
            (lambda d: d[("info", "-plist", "disk7s2")].update(MountPoint="/Volumes/private"),
             "source-volume-mounted-or-unknown"),
            (lambda d: d[("info", "-plist", "disk7s2")].pop("MountPoint"), "source-volume-mounted-or-unknown"),
        ]
        for change, reason in cases:
            with self.subTest(reason=reason):
                data = fixture()
                change(data)
                with self.assertRaisesRegex(apfs.Refused, reason):
                    apfs.inspect("disk4", "disk5", lambda *args: data[args])

    def test_refuses_unparseable_or_oversized_discovery_without_exposing_tool_output(self):
        for output in [b"private!", b"<plist><dict>", b"x" * (apfs.MAX_PLIST_BYTES + 1)]:
            with self.subTest(size=len(output)), mock.patch.object(
                apfs.subprocess, "run", return_value=subprocess.CompletedProcess([], 0, stdout=output)
            ):
                with self.assertRaisesRegex(apfs.Refused, "^diskutil-observation-failed$"):
                    apfs.diskutil("list", "-plist", "external", "physical")

    def test_silicon_layout_observes_system_group_and_both_auxiliary_containers(self):
        data = silicon_fixture()
        observe = mock.Mock(side_effect=lambda *args: data[args])
        result = apfs.inspect("disk4", "disk5", observe, apple_silicon_layout=True)
        self.assertEqual({"state": "lab-candidate-observed", "capacity_bytes": CAPACITY,
                          "logical_sector_bytes": 512, "apfs_volume_count": 4,
                          "apfs_auxiliary_container_count": 2}, result)
        observe.assert_any_call(*GROUP)
        for device in ("disk8s1", "disk9s1"):
            observe.assert_any_call("info", "-plist", device)
        with self.assertRaisesRegex(apfs.Refused, "unexpected-source-partitions"):
            apfs.inspect("disk4", "disk5", observe)

    def test_silicon_observation_refuses_absent_aliased_or_active_auxiliary_containers(self):
        cases = [
            (lambda d: d[INVENTORY]["AllDisksAndPartitions"][0]["Partitions"].pop(), "unexpected-source-partitions"),
            (lambda d: d[CONTAINER]["Containers"].pop(), "single-apfs-container-required"),
            (lambda d: d[CONTAINER]["Containers"][-1].update(ContainerReference="disk5"), "apfs-container-alias"),
            (lambda d: d[CONTAINER]["Containers"][-1].update(ContainerReference="disk8"), "apfs-container-alias"),
            (lambda d: d[CONTAINER]["Containers"][-1].update(
                APFSContainerUUID=d[CONTAINER]["Containers"][-2]["APFSContainerUUID"]), "apfs-container-alias"),
            (lambda d: d[BOOT].update(APFSContainerReference="disk8"), "source-is-running-system"),
            (lambda d: d["info", "-plist", "disk9s1"].update(MountPoint="/Volumes/Recovery"),
             "source-volume-mounted-or-unknown"),
            (lambda d: d[CONTAINER]["Containers"][-1]["Volumes"][0].update(Locked=True),
             "encrypted-or-unknown-apfs"),
        ]
        for change, reason in cases:
            data = silicon_fixture()
            change(data)
            with self.subTest(reason=reason), self.assertRaisesRegex(apfs.Refused, reason):
                apfs.inspect("disk4", "disk5", lambda *args: data[args], apple_silicon_layout=True)

    def test_cli_refuses_non_macos_without_invoking_diskutil(self):
        with mock.patch.object(sys, "platform", "linux"), mock.patch.object(
            sys, "argv", ["inspect_macos_apfs.py", "--source", "disk4", "--target", "disk5"]
        ), mock.patch.object(apfs, "diskutil") as observe, contextlib.redirect_stdout(io.StringIO()) as stdout:
            self.assertEqual(2, apfs.main())
        observe.assert_not_called()
        self.assertEqual({"state": "unsupported", "reason": "macos-required"}, json.loads(stdout.getvalue()))
