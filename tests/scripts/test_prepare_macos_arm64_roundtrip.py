import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
import prepare_macos_arm64_roundtrip as lab


class Arm64RoundtripTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name).resolve()
        self.source_home = root / "source"
        self.source = "vaultsync-lab-sequoia"
        self.source_dir = self.source_home / "vms" / self.source
        self.source_dir.mkdir(parents=True)
        for part in lab.COMPONENTS:
            (self.source_dir / part).write_bytes(part.encode())
        self.output = root / "output"
        self.calls = []
        self.info = {"OS": "darwin", "State": "stopped", "Running": False, "DiskFormat": "raw"}
        self.usage = SimpleNamespace(total=100 * lab.GIB, free=50 * lab.GIB)
        self.imported_mutation = None
        self.source_mutation = False

    def run_tart(self, home, *args):
        self.calls.append((home, *args))
        if args[0] == "get":
            return json.dumps(self.info)
        if args[0] == "export":
            Path(args[2]).write_bytes(b"capture")
            if self.source_mutation:
                (self.source_dir / "disk.img").write_bytes(b"changed")
        elif args[0] == "import":
            target = home / "vms" / args[2]
            shutil.copytree(self.source_dir, target)
            if self.imported_mutation:
                (target / self.imported_mutation).write_bytes(b"changed")
        else:
            self.fail(f"Unexpected Tart operation {args[0]}")

    def prepare(self):
        return lab.prepare(self.source_home, self.source, self.output, self.run_tart, lambda _: self.usage)

    def test_restores_into_separate_empty_home_and_fingerprints_all_boot_components(self):
        receipt = self.prepare()
        self.assertEqual("restored-readback-verified", receipt["state"])
        self.assertFalse(receipt["boot_observed"])
        self.assertEqual(set(lab.COMPONENTS), set(receipt["components"]))
        self.assertEqual(self.output / "restored-tart", next(call[0] for call in self.calls if call[1] == "import"))
        self.assertEqual(receipt, json.loads((self.output / "receipt.json").read_text()))

    def test_refuses_running_or_suspended_guest(self):
        for state in ("running", "suspended"):
            self.info["State"] = state
            with self.subTest(state=state), self.assertRaisesRegex(lab.Refused, "stopped"):
                self.prepare()
        self.assertFalse(self.output.exists())

    def test_refuses_existing_destination_and_insufficient_space(self):
        self.usage.free = lab.GIB
        with self.assertRaisesRegex(lab.Refused, "Insufficient space"):
            self.prepare()
        self.output.mkdir()
        with self.assertRaisesRegex(lab.Refused, "new output"):
            self.prepare()

    def test_detects_source_changed_during_export(self):
        self.source_mutation = True
        with self.assertRaisesRegex(lab.Refused, "Source components changed"):
            self.prepare()
        self.assertFalse(any(call[1] == "import" for call in self.calls))

    def test_refuses_readback_changes_in_the_restored_boot_state(self):
        self.imported_mutation = "nvram.bin"
        with self.assertRaisesRegex(lab.Refused, "Restored disk, boot state"):
            self.prepare()
        self.assertFalse((self.output / "receipt.json").exists())

    def test_refuses_an_image_alias_or_layer(self):
        (self.source_dir / "overlay.asif").touch()
        with self.assertRaisesRegex(lab.Refused, "layered"):
            self.prepare()
        (self.source_dir / "overlay.asif").unlink()
        disk = self.source_dir / "disk.img"
        disk.unlink()
        disk.symlink_to(self.source_dir / "nvram.bin")
        with self.assertRaisesRegex(lab.Refused, "Invalid lab component"):
            self.prepare()
