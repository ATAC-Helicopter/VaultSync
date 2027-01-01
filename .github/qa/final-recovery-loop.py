from __future__ import annotations

import contextlib
import csv
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import socket
import subprocess
import sys
import time

ROOT = Path.cwd().resolve()
EVIDENCE = ROOT / "evidence"
MEDIA = ROOT / "media/recovery.raw"
SECTORS = 512
UUID = r"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}"
MARKER = "VAULTSYNC-LINUX-FIXTURE-23A8386B"
console_rows = runpy.run_path(str(Path(__file__).with_name("vt-console-qa.py")))["console_rows"]
DRIVERS = "/usr/share/OVMF"


def run(*args: str, **kwargs):
    return subprocess.run(args, check=True, **kwargs)


def sha(path: Path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


class Guest:
    def __init__(self, name, drives, *, boot_order="c", firmware=None, windows=False, video="std"):
        self.name = name
        self.qmp = ROOT / (name + ".sock")
        self.serial = EVIDENCE / (name + ".serial")
        self.ppm = ROOT / (name + ".ppm")
        vars_path = firmware or ROOT / (name + ".vars")
        if not vars_path.exists():
            shutil.copyfile(f"{DRIVERS}/OVMF_VARS_4M.fd", vars_path)
        kvm = os.access("/dev/kvm", os.R_OK | os.W_OK)
        accelerator = "kvm" if kvm else "tcg"
        memory, cores = ("5120", "4") if windows else ("3072", "2")
        cpu = ["-cpu", "host"] if kvm else []
        self.command = ["qemu-system-x86_64", "-machine", f"q35,accel={accelerator}",
            "-m", memory, "-smp", cores, *cpu, "-no-reboot", "-nic", "none", "-display", "none", "-vga", video,
            "-device", "qemu-xhci", "-device", "usb-tablet",
            "-drive", f"if=pflash,format=raw,readonly=on,file={DRIVERS}/OVMF_CODE_4M.fd",
            "-drive", f"if=pflash,format=raw,file={vars_path}",
            "-boot", f"order={boot_order}",
            "-qmp", f"unix:{self.qmp},server=on,wait=off",
            "-serial", f"file:{self.serial}", *drives]

    def __enter__(self):
        log = (EVIDENCE / f"{self.name}.qemu.log").open("xb")
        try:
            self.process = subprocess.Popen(self.command, stdin=subprocess.DEVNULL, stdout=log, stderr=log)
        finally:
            log.close()
        end = time.monotonic() + 12
        while time.monotonic() < end:
            if self.qmp.exists():
                return self
            if self.process.poll() is not None:
                break
            time.sleep(.3)
        self.__exit__(None, None, None)
        raise RuntimeError(f"QEMU did not open its private control socket: {self.name}")

    def __exit__(self, *_):
        if self.process.poll() is not None:
            return
        with contextlib.suppress(OSError, RuntimeError):
            self.rpc("quit")
        try:
            self.process.wait(timeout=8)
        except subprocess.TimeoutExpired:
            self.process.terminate()
            self.process.wait(timeout=12)

    def rpc(self, command, arguments=None):
        with socket.socket(socket.AF_UNIX) as conn:
            conn.settimeout(5)
            conn.connect(str(self.qmp))
            with conn.makefile("rwb") as stream:
                json.loads(stream.readline())
                def send(name, values):
                    data = {"execute": name}
                    if values:
                        data["arguments"] = values
                    stream.write(json.dumps(data).encode() + b"\n")
                    stream.flush()
                    while line := stream.readline():
                        response = json.loads(line)
                        if "return" in response:
                            return response["return"]
                        if "error" in response:
                            raise RuntimeError(response["error"])
                    raise RuntimeError("QMP disconnected without responding")
                send("qmp_capabilities", None)
                return send(command, arguments)

    def key(self, *codes):
        self.rpc("send-key", {"keys": [{"type":"qcode","data":code} for code in codes], "hold-time": 65})
        time.sleep(.085)

    def type(self, command):
        for char in command:
            self.key({" ":"spc","-":"minus"}.get(char, char))
        self.key("ret")

    def words(self):
        self.rpc("screendump", {"filename": str(self.ppm)})
        report = subprocess.check_output(["tesseract", str(self.ppm), "stdout", "--psm", "11", "tsv"], stderr=subprocess.DEVNULL, text=True)
        rows = [row for row in csv.DictReader(report.splitlines(), delimiter="\t") if row["text"].strip()]
        return rows

    def wait_screen(self, label, phrase, seconds=80, console=False):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            if self.process.poll() is not None:
                raise RuntimeError(f"{self.name} exited while waiting for {label}")
            if console:
                self.rpc("screendump", {"filename": str(self.ppm)})
                data = "\n".join(console_rows(self.ppm, ROOT / "linux-font-8x16.c"))
            else:
                words = self.words()
                data = " ".join(row["text"] for row in words)
            (EVIDENCE / f"{self.name}-{label}.txt").write_text(data)
            if re.search(phrase, data, re.IGNORECASE):
                shutil.copyfile(self.ppm, EVIDENCE / f"{self.name}-{label}.ppm")
                print(f"{self.name} {label}: {data[-220:].strip()}", flush=True)
                return data
            terminal_failure = any(message in data for message in (
                "Recovery did not complete", "Recovery was refused", "The image files could not be accessed",
                "Recovery was cancelled", "Capture result: Capture refused",
            ))
            if terminal_failure:
                shutil.copyfile(self.ppm, EVIDENCE / f"{self.name}-{label}.ppm")
                raise RuntimeError(f"{self.name} returned a terminal failure before {label}")
            if label in {"stored-copy", "written"} and self.serial.is_file():
                serial = self.serial.read_text(errors="replace")
                if re.search(r"VSREC1\|1\|19\|[1-9]", serial):
                    shutil.copyfile(self.ppm, EVIDENCE / f"{self.name}-{label}.ppm")
                    raise RuntimeError(f"{self.name} reported recovery-host failure; see the guest serial receipt")
            time.sleep(2)
        shutil.copyfile(self.ppm, EVIDENCE / f"{self.name}-{label}.ppm")
        raise RuntimeError(f"{self.name} did not show {label}")

    def click(self, text):
        words = self.words()
        wanted = text.lower().split()
        found = None
        for idx in range(len(words) - len(wanted) + 1):
            section = words[idx:idx + len(wanted)]
            if [row["text"].lower().strip(".,") for row in section] == wanted:
                left = int(section[0]["left"])
                right = int(section[-1]["left"]) + int(section[-1]["width"])
                top = int(section[0]["top"])
                found = ((left + right) // 2, top + int(section[0]["height"]) // 2)
                break
        if found is None:
            raise RuntimeError(f"Could not locate '{text}' in {self.name}")
        with self.ppm.open("rb") as image:
            assert image.readline().strip() == b"P6"
            width, height = map(int, image.readline().split())
        x, y = found
        events = [{"type":"abs","data":{"axis":axis,"value":round(pixel * 32767 / size)}}
                  for axis,pixel,size in (("x",x,width),("y",y,height))]
        self.rpc("input-send-event", {"events": events})
        for state in (True, False):
            self.rpc("input-send-event", {"events":[{"type":"btn","data":{"button":"left","down":state}}]})
            time.sleep(.07)
        time.sleep(.5)

    def wait_serial(self, needle, seconds, poweroff=False, *, poll_interval=1):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            found = self.serial.is_file() and needle in self.serial.read_text(errors="replace")
            if found and (not poweroff or self.process.poll() == 0):
                return
            if self.process.poll() is not None:
                break
            time.sleep(poll_interval)
        raise RuntimeError(f"{self.name} did not report {needle}")

    def shutdown(self, timeout=60):
        if self.process.poll() is None:
            self.rpc("system_powerdown")
        if self.process.wait(timeout=timeout) != 0:
            raise RuntimeError(f"{self.name} did not shut down cleanly")


def virtio(path, *, fmt="raw", readonly=False, serial=None):
    if not path.is_file() or path.is_symlink() or not path.resolve().is_relative_to(ROOT):
        raise ValueError(f"Refusing disk input outside the disposable regular-file workspace: {path}")
    identifier = re.sub(r"[^a-zA-Z0-9]", "", path.stem)
    value = f"file={path},format={fmt},if=none,id={identifier}"
    device = f"virtio-blk-pci,drive={identifier}"
    if readonly:
        value += ",readonly=on"
    else:
        value += ",discard=unmap,detect-zeroes=unmap"
    if serial:
        device += f",serial={serial}"
    return ["-drive", value, "-device", device]


def format_volume(path, capacity, uuid, mode, gid):
    if path.exists() or path.is_symlink() or not re.fullmatch(UUID, uuid):
        raise ValueError("Refusing to format existing media or unknown fixture")
    with path.open("xb") as stream:
        stream.truncate(capacity)
    run("mkfs.ext4", "-q", "-F", "-m", "0", "-U", uuid, "-E", f"root_owner=0:{gid}", str(path))
    run("debugfs", "-w", "-R", f"set_inode_field <2> mode 0{mode}", str(path), stdout=subprocess.DEVNULL)
    if path.name == "scratch.raw":
        # The installed capture role requires a preprovisioned root:root 0700 parent.
        for command in ("mkdir /captures", "set_inode_field /captures mode 040700",
                        "set_inode_field /captures uid 0", "set_inode_field /captures gid 0"):
            run("debugfs", "-w", "-R", command, str(path), stdout=subprocess.DEVNULL)
        receipt = subprocess.check_output(["debugfs", "-R", "stat /captures", str(path)],
                                          stderr=subprocess.DEVNULL, text=True)
        assert re.search(r"Mode:\s+0700\b", receipt) and re.search(r"User:\s+0\s+Group:\s+0\b", receipt)


def menu(guest, restore=False):
    guest.wait_screen("menu", r"create disk image.*restore disk image", 130)
    if restore:
        guest.key("down")
    guest.key("ret")


def challenge(guest, source, desc):
    text = guest.wait_screen(desc, rf"type exactly\s+{source}\s+{UUID}", 120, console=True)
    code = re.search(rf"type exactly\s+({source}\s+{UUID})", text, re.I)[1]
    guest.type(" ".join(code.lower().split()))


def prepare_linux():
    base = ROOT / "debian.qcow2"
    seed = ROOT / "seed.iso"
    config = ROOT / "nocloud.yml"
    config.write_text("""#cloud-config
write_files:
  - path: /etc/vaultsync-fixture
    permissions: '0444'
    content: VAULTSYNC-LINUX-FIXTURE-23A8386B
  - path: /etc/systemd/system/vaultsync-fixture.service
    content: |
      [Unit]
      Description=Disposable recovery QA marker
      After=local-fs.target
      [Service]
      Type=oneshot
      ExecStart=/bin/sh -c 'cat /etc/vaultsync-fixture > /dev/ttyS0; echo > /dev/ttyS0'
      [Install]
      WantedBy=multi-user.target
runcmd:
  - systemctl daemon-reload
  - systemctl enable --now vaultsync-fixture.service
  - touch /etc/cloud/cloud-init.disabled
power_state:
  mode: poweroff
  timeout: 30
  condition: true
""")
    meta = ROOT / "metadata.yml"
    meta.write_text("instance-id: vaultsync-recovery-23a8386b\nlocal-hostname: vaultsync-recovery-fixture\n")
    run("cloud-localds", str(seed), str(config), str(meta))
    run("cp", "--reflink=auto", str(base), "provisioned.qcow2")
    with Guest("linux-source", virtio(ROOT / "provisioned.qcow2", fmt="qcow2") + ["-drive", f"file={seed},media=cdrom,readonly=on,format=raw"]) as guest:
        guest.wait_serial(MARKER, 280, poweroff=True)
    source = ROOT / "source.raw"
    run("qemu-img", "convert", "-O", "raw", "provisioned.qcow2", str(source))
    run("sgdisk", "--verify", str(source))
    return source


def recover(source, maximum):
    size = source.stat().st_size
    assert 1 << 30 <= size <= maximum and size % SECTORS == 0
    original = sha(source)
    disk_timeout = max(480, (size >> 30) * 120)
    scratch, exported, target = (ROOT / name for name in ("scratch.raw", "export.raw", "target.raw"))
    for file, label, mode, gid in ((scratch, "scratch", "40700", 0), (exported, "export", "40750", 60999)):
        uuid = (ROOT / f"media-evidence/{label}-uuid").read_text().strip()
        # Capture keeps the original on scratch. Restore needs room for another full image.
        capacity = (2 * size if label == "scratch" else size) + (2 << 30)
        format_volume(file, capacity, uuid, mode, gid)
    with target.open("xb") as stream:
        stream.truncate(size)
    common = (virtio(MEDIA, readonly=True, serial="VS-QA-MEDIA")
              + virtio(scratch, serial="VS-QA-SCRATCH") + virtio(exported, serial="VS-QA-EXPORT"))
    with Guest("capture", common + virtio(source, readonly=True, serial="VS-QA-SOURCE")) as guest:
        menu(guest)
        challenge(guest, "vdd", "capture-challenge")
        guest.wait_screen("stored-copy", r"Copy verified and available", max(900, disk_timeout), console=True)
        guest.shutdown()
    assert sha(source) == original
    stats = subprocess.check_output(["tune2fs", "-l", str(scratch)], text=True)
    free_blocks = int(re.search(r"^Free blocks:\s+(\d+)$", stats, re.M)[1])
    block_size = int(re.search(r"^Block size:\s+(\d+)$", stats, re.M)[1])
    free_bytes = free_blocks * block_size
    (EVIDENCE / "scratch-capacity.txt").write_text(
        f"restore image bytes: {size}\nscratch available bytes after capture: {free_bytes}\n")
    if free_bytes < size + (16 << 20):
        raise RuntimeError("The disposable ext4 scratch is too small after capture")
    with Guest("restore", common + virtio(target, serial="VS-QA-TARGET"), video="virtio") as guest:
        menu(guest, restore=True)
        screen = guest.wait_screen("images", r"\b[0-9a-f]{8}\b.*bytes", 120)
        image_id = re.search(r"\b[0-9a-f]{8}\b(?=.*bytes)", screen, re.I)[0]
        guest.click(image_id)
        guest.words()
        shutil.copyfile(guest.ppm, EVIDENCE / "restore-selected-image.ppm")
        guest.click("Continue")
        guest.words()
        shutil.copyfile(guest.ppm, EVIDENCE / "restore-after-continue.ppm")
        guest.wait_screen("target", r"Choose destination disk", 3 * disk_timeout)
        guest.click("vdd")
        guest.click("Continue")
        guest.wait_screen("review", r"Acknowledge review", 60)
        guest.click("Acknowledge review")
        guest.wait_screen("physical", r"Waiting for physical confirmation", 30)
        guest.key("ctrl", "alt", "f1")
        challenge(guest, "vdd", "overwrite-challenge")
        guest.key("ctrl", "alt", "f2")
        guest.wait_screen("written", r"disk was written and read back", disk_timeout)
        guest.click("Close")
        guest.shutdown()
    run("qemu-img", "compare", "-f", "raw", "-F", "raw", str(source), str(target))
    return target, original, size


def linux_loop():
    source = prepare_linux()
    target, original, size = recover(source, 8 << 30)
    with Guest("linux-restored-target-only", virtio(target)) as guest:
        guest.wait_serial(MARKER, 240)
        guest.wait_serial("vaultsync-recovery-fixture login:", 120)
        guest.shutdown(timeout=120)
    receipt = {"profile": "uefi-gpt-ext4-512", "sourceCommit": "b38a0a418742f2de46048bf30ee6206fede4ccaf",
        "mediaSha256": sha(MEDIA), "initialDiskSha256": original, "targetByteCount": size,
        "targetOnlyColdBootMarker": MARKER, "restoredBytesComparedBeforeBoot": True, "cleanGuestShutdown": True}
    (EVIDENCE / "release-recovery-linux-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")


if __name__ == "__main__":
    linux_loop()
