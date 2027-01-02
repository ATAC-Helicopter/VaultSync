import plistlib
import unittest
from pathlib import Path

from test_inspect_macos_apfs import CONTAINER, GROUP, INVENTORY, TARGET, fixture
from smoke_macos_apfs_vm import Refused, smoke


class MacosApfsVmSmokeTests(unittest.TestCase):
    def setUp(self):
        self.work = Path("/lab-fixture")
        self.images = {
            str(self.work / "source.dmg"): [
                {"dev-entry": "/dev/disk7", "content-hint": "Apple_APFS"},
                {"dev-entry": "/dev/disk4", "content-hint": "GUID_partition_scheme"},
                {"dev-entry": "/dev/disk4s2", "content-hint": "Apple_APFS"},
            ],
            str(self.work / "target.dmg"): [{"dev-entry": "/dev/disk5"}],
        }
        self.attached = {"/unrelated/image.dmg": [{"dev-entry": "/dev/disk1"}]}
        self.detached = []
        self.data = fixture()
        self.data[("list", "-plist", "disk4")] = self.data[INVENTORY]
        self.data[INVENTORY] = {"AllDisksAndPartitions": []}
        self.data[GROUP]["Containers"][0]["VolumeGroups"] = []

    def invoke(self, command, *args):
        if command == "create":
            self.assertIn(str(args[-1]), self.images)
            self.assertNotIn("-ov", args)
            self.assertNotIn("-format", args)
        elif command == "attach":
            self.assertEqual(("-nomount", "-readonly"), args[:-1])
            path = str(args[-1])
            self.attached[path] = self.images[path]
        elif command == "info":
            return plistlib.dumps({"images": [{"image-path": path, "system-entities": entities}
                                             for path, entities in self.attached.items()]})
        elif command == "detach":
            self.assertEqual(1, len(args))
            device = args[0]
            self.detached.append(device)
            path = next(path for path, entries in self.attached.items()
                        if any(entry["dev-entry"] == device for entry in entries))
            self.assertIn(path, self.images)
            del self.attached[path]
        else:
            self.fail("Unexpected disk image command")
        return b""

    def observe(self, *args):
        self.assertIn(args, (CONTAINER, GROUP, INVENTORY, TARGET, ("list", "-plist", "disk4")))
        return self.data[args]

    def test_virtual_images_are_observed_and_only_owned_backing_disks_are_detached(self):
        result = smoke(self.work, self.invoke, self.observe)
        self.assertEqual("vm-apfs-observed", result["state"])
        self.assertEqual(["/dev/disk5", "/dev/disk4"], self.detached)
        self.assertIn("/unrelated/image.dmg", self.attached)

    def test_virtual_image_can_omit_physical_store_metadata(self):
        container = self.data[CONTAINER]["Containers"][0]
        del container["Fusion"]
        del container["DesignatedPhysicalStore"]
        result = smoke(self.work, self.invoke, self.observe)
        self.assertEqual("vm-apfs-observed", result["state"])

    def test_virtual_fixture_refuses_metadata_that_conflicts_with_the_observed_store(self):
        self.data[CONTAINER]["Containers"][0]["DesignatedPhysicalStore"] = "disk6s2"
        with self.assertRaisesRegex(Refused, "apfs-store-metadata-mismatch"):
            smoke(self.work, self.invoke, self.observe)
        self.assertEqual(["/dev/disk5", "/dev/disk4"], self.detached)

    def test_refusal_still_detaches_both_owned_images(self):
        self.data[GROUP]["Containers"][0]["VolumeGroups"] = [{"Volumes": []}]
        with self.assertRaisesRegex(Refused, "unexpected-system-group-on-data-fixture"):
            smoke(self.work, self.invoke, self.observe)
        self.assertEqual(["/dev/disk5", "/dev/disk4"], self.detached)
