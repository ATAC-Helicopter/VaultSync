import json
import shutil
import socket
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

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
        self.archive_mutation = False

    def run_tart(self, home, *args):
        self.calls.append((home, *args))
        if args[0] == "get":
            return json.dumps(self.info)
        if args[0] == "export":
            Path(args[2]).write_text(json.dumps({name: (self.source_dir / name).read_bytes().hex()
                                                 for name in lab.COMPONENTS}))
            if self.source_mutation:
                (self.source_dir / "disk.img").write_bytes(b"changed")
        elif args[0] == "import":
            target = home / "vms" / args[2]
            target.mkdir(parents=True)
            archive = Path(args[1])
            for name, blob in json.loads(archive.read_text()).items():
                (target / name).write_bytes(bytes.fromhex(blob))
            if self.archive_mutation:
                with archive.open("ab") as stream:
                    stream.write(b"changed")
            if self.imported_mutation:
                (target / self.imported_mutation).write_bytes(b"changed")
        else:
            self.fail(f"Unexpected Tart operation {args[0]}")

    def prepare(self):
        return lab.prepare(self.source_home, self.source, self.output, self.run_tart, lambda _: self.usage)

    def capture(self):
        return lab.capture(self.source_home, self.source, self.output, self.run_tart, lambda _: self.usage)

    def restore(self, output):
        return lab.restore(self.output, output, self.run_tart, lambda _: self.usage)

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

    def test_restores_export_after_source_is_removed(self):
        captured = self.capture()
        self.assertEqual("archive-created", captured["state"])
        self.assertFalse(any(call[1] == "import" for call in self.calls))
        shutil.rmtree(self.source_home)
        self.calls.clear()
        destination = self.output.with_name("destination")
        restored = self.restore(destination)
        self.assertEqual(captured["capture_sha256"], restored["capture_sha256"])
        self.assertEqual(captured["components"], restored["components"])
        self.assertTrue(all(call[0] == destination / "restored-tart" for call in self.calls))

    def test_refuses_modified_capture_before_creating_destination(self):
        self.capture()
        archive = self.output / lab.ARCHIVE
        contents = archive.read_bytes()
        archive.write_bytes(b" " + contents[1:])
        destination = self.output.with_name("destination")
        with self.assertRaisesRegex(lab.Refused, "archive differs"):
            self.restore(destination)
        self.assertFalse(destination.exists())
        self.assertFalse(any(call[1] == "import" for call in self.calls))

    def test_refuses_restore_when_archive_changed_after_import(self):
        self.capture()
        self.archive_mutation = True
        destination = self.output.with_name("destination")
        with self.assertRaisesRegex(lab.Refused, "archive changed during restore"):
            self.restore(destination)
        self.assertFalse((destination / "receipt.json").exists())

    def test_refuses_restore_into_capture_workspace_and_when_space_is_short(self):
        self.capture()
        with self.assertRaisesRegex(lab.Refused, "new output"):
            self.restore(self.output / "nested")
        self.usage.free = lab.GIB
        destination = self.output.with_name("destination")
        with self.assertRaisesRegex(lab.Refused, "Insufficient space"):
            self.restore(destination)
        self.assertFalse(destination.exists())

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

    def test_boot_launches_only_from_restored_home_without_marking_boot_observed(self):
        receipt = self.prepare()
        launches = []
        lab.boot_restored(self.source_home, self.source, self.output, self.run_tart, launches.append)
        self.assertEqual([self.output / "restored-tart"], launches)
        self.assertEqual(receipt, json.loads((self.output / "receipt.json").read_text()))

    def test_boot_refuses_source_or_target_changed_after_readback(self):
        self.prepare()
        for directory in (self.source_dir, self.output / "restored-tart" / "vms" / lab.TARGET):
            disk = directory / "disk.img"
            original = disk.read_bytes()
            disk.write_bytes(b"changed")
            with self.subTest(directory=directory), self.assertRaisesRegex(lab.Refused, "components differ"):
                lab.boot_restored(self.source_home, self.source, self.output, self.run_tart,
                                  lambda _: self.fail("Unexpected boot"))
            disk.write_bytes(original)

    def test_boot_refuses_when_guest_is_running(self):
        self.prepare()
        self.info["Running"] = True
        with self.assertRaisesRegex(lab.Refused, "stopped"):
            lab.boot_restored(self.source_home, self.source, self.output, self.run_tart,
                              lambda _: self.fail("Unexpected boot"))

    def test_launcher_passes_only_a_local_datagram_socket_for_network(self):
        def verify(command, **options):
            fd, = options["pass_fds"]
            self.assertEqual(
                ["tart", "run", lab.TARGET, "--net-fd", str(fd),
                 "--no-clipboard", "--no-audio", "--no-usb-accessories"],
                command,
            )
            self.assertEqual(str(self.output), options["env"]["TART_HOME"])
            with socket.fromfd(fd, socket.AF_UNIX, socket.SOCK_DGRAM) as endpoint:
                self.assertEqual(socket.SOCK_DGRAM, endpoint.getsockopt(socket.SOL_SOCKET, socket.SO_TYPE))
                endpoint.getpeername()

        with patch.object(lab.subprocess, "run", side_effect=verify) as run:
            lab.launch_offline(self.output)
        run.assert_called_once()
