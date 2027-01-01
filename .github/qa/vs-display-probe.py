from concurrent.futures import ThreadPoolExecutor
import importlib.util
from pathlib import Path
import re
import subprocess

spec = importlib.util.spec_from_file_location("boot_qa", Path(__file__).with_name("final-recovery-loop.py"))
qa = importlib.util.module_from_spec(spec)
spec.loader.exec_module(qa)

def make_diagnostic_copy():
    identity = subprocess.check_output(["sgdisk", "--info=3", str(qa.MEDIA)], text=True)
    first = int(re.search(r"First sector: (\d+)", identity)[1])
    last = int(re.search(r"Last sector: (\d+)", identity)[1])
    part = qa.ROOT / "display-debug.ext4"
    qa.run("dd", f"if={qa.MEDIA}", f"of={part}", "bs=512", f"skip={first}", f"count={last - first + 1}", "conv=sparse", "status=none")
    unit = qa.ROOT / "qa-display-log.service"
    unit.write_text("""[Unit]
Description=Disposable recovery QA log collector
After=vaultsync-recovery-display.service

[Service]
Type=oneshot
ExecStart=/bin/sh -c 'sleep 25; echo VSQA_XORG_BEGIN; cat /run/vaultsync-recovery-display/Xorg.log; echo VSQA_XORG_END'
StandardOutput=journal+console
StandardError=journal+console
""")
    for command in (
        f"write {unit} /etc/systemd/system/qa-display-log.service",
        "symlink /etc/systemd/system/multi-user.target.wants/qa-display-log.service ../qa-display-log.service",
    ):
        qa.run("debugfs", "-w", "-R", command, str(part))
    copy = qa.ROOT / "display-diagnostic.raw"
    qa.run("cp", "--sparse=always", str(qa.MEDIA), str(copy))
    qa.run("dd", f"if={part}", f"of={copy}", "bs=512", f"seek={first}", "conv=notrunc", "status=none")
    if qa.sha(copy) == qa.sha(qa.MEDIA):
        raise RuntimeError("Diagnostics must use a separate changed image")
    return copy

def probe(media, video, diagnostic):
    label = "diagnostic-std" if diagnostic else "exact-virtio"
    scratch = qa.ROOT / f"{label}-scratch.raw"
    exported = qa.ROOT / f"{label}-exports.raw"
    for path, uuid_file, mode, gid in ((scratch, "scratch", "40700", 0), (exported, "export", "40750", 60999)):
        qa.format_volume(path, 256 << 20, (qa.ROOT / f"media-evidence/{uuid_file}-uuid").read_text().strip(), mode, gid)
    disks = (qa.virtio(media, readonly=True, serial="VS-QA-MEDIA")
             + qa.virtio(scratch, serial="VS-QA-SCRATCH") + qa.virtio(exported, serial="VS-QA-EXPORT"))
    with qa.Guest(label, disks, video=video) as guest:
        qa.menu(guest, restore=True)
        if diagnostic:
            guest.wait_serial("VSQA_XORG_END", 180)
        else:
            guest.wait_screen("restore-wizard", r"Recovery images|No recovery copies found|Choose image folder", 135)
        guest.shutdown()

if __name__ == "__main__":
    diagnostic_media = make_diagnostic_copy()
    with ThreadPoolExecutor(max_workers=2) as jobs:
        futures = [jobs.submit(probe, qa.MEDIA, "virtio", False), jobs.submit(probe, diagnostic_media, "std", True)]
        failures = []
        for future in futures:
            try:
                future.result()
            except RuntimeError as error:
                failures.append(str(error))
        if failures:
            raise SystemExit("; ".join(failures))
