import base64
import hashlib
import importlib.util
import json
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import time
import sys

spec = importlib.util.spec_from_file_location("boot_qa", Path(__file__).with_name("final-recovery-loop.py"))
qa = importlib.util.module_from_spec(spec)
spec.loader.exec_module(qa)
MARKER = "VaultSync NTFS QA fixture 23a8386b"
FIXTURE_HASH = hashlib.sha256(MARKER.encode()).hexdigest().upper()
WINDOWS_ISO_SHA256 = "e4ab2e3535be5748252a8d5d57539a6e59be8d6726345ee10e7afd2cb89fefb5"
ROOT = qa.ROOT
WIN_SIZE = 36 << 30

def answer_disk():
    def encoded(script):
        return base64.b64encode(script.encode("utf-16-le")).decode("ascii")
    def powershell(script):
        return "powershell.exe -NoProfile -EncodedCommand " + encoded(script)
    check = powershell(
        f"if ((Get-FileHash -Algorithm SHA256 C:/VaultSyncQA/fixture.txt).Hash -eq '{FIXTURE_HASH}') "
        "{ Write-Host 'VAULTSYNC NTFS BOOT VERIFIED'; Start-Sleep -Seconds 30; shutdown.exe /s /t 0 } "
        "else { Write-Host 'VAULTSYNC NTFS FIXTURE MISMATCH'; Start-Sleep -Seconds 60; exit 1 }"
    )
    setup_command = powershell(
        "powercfg.exe -hibernate off; "
        "New-Item C:/VaultSyncQA -ItemType Directory -Force | Out-Null; "
        f"[IO.File]::WriteAllText('C:/VaultSyncQA/fixture.txt', '{MARKER}', [Text.Encoding]::ASCII); "
        "Set-ItemProperty 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Run' -Name VaultSyncQa "
        "-Value 'cmd.exe /c C:\\VaultSyncQA\\verify.cmd'; "
        "Write-Host 'VAULTSYNC NTFS SOURCE READY'; Start-Sleep -Seconds 18; shutdown.exe /s /t 0"
    )
    # This generated account exists only inside the disposable, networkless VM.
    password = secrets.token_hex(18) + "aQ3"
    folder = ROOT / "answer"
    folder.mkdir(mode=0o700)
    setup_batch = (
        "@echo off\r\n"
        "mkdir C:\\VaultSyncQA 2>nul\r\n"
        'copy /y "%~dp0verify.cmd" "C:\\VaultSyncQA\\verify.cmd" >nul\r\n'
        "if errorlevel 1 exit /b 1\r\n"
        + setup_command + "\r\n"
    )
    (folder / "vs-qa.cmd").write_bytes(setup_batch.encode("ascii"))
    (folder / "verify.cmd").write_bytes(("@echo off\r\n" + check + "\r\n").encode("ascii"))
    setup = r"cmd.exe /c for %d in (D E F G H I) do @if exist %d:\vs-qa.cmd call %d:\vs-qa.cmd"
    answer = folder / "Autounattend.xml"
    base = 'processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS"'
    answer.write_text(f"""<?xml version="1.0" encoding="utf-8"?>
<unattend xmlns="urn:schemas-microsoft-com:unattend" xmlns:wcm="http://schemas.microsoft.com/WMIConfig/2002/State">
  <settings pass="windowsPE">
    <component name="Microsoft-Windows-International-Core-WinPE" {base}>
      <SetupUILanguage><UILanguage>en-US</UILanguage></SetupUILanguage>
      <InputLocale>en-US</InputLocale><SystemLocale>en-US</SystemLocale><UILanguage>en-US</UILanguage><UserLocale>en-US</UserLocale>
    </component>
    <component name="Microsoft-Windows-Setup" {base}>
      <DiskConfiguration>
        <Disk wcm:action="add"><DiskID>0</DiskID><WillWipeDisk>true</WillWipeDisk>
          <CreatePartitions>
            <CreatePartition wcm:action="add"><Order>1</Order><Type>EFI</Type><Size>260</Size></CreatePartition>
            <CreatePartition wcm:action="add"><Order>2</Order><Type>MSR</Type><Size>16</Size></CreatePartition>
            <CreatePartition wcm:action="add"><Order>3</Order><Type>Primary</Type><Extend>true</Extend></CreatePartition>
          </CreatePartitions>
          <ModifyPartitions>
            <ModifyPartition wcm:action="add"><Order>1</Order><PartitionID>1</PartitionID><Format>FAT32</Format><Label>System</Label></ModifyPartition>
            <ModifyPartition wcm:action="add"><Order>2</Order><PartitionID>3</PartitionID><Format>NTFS</Format><Label>WindowsQA</Label><Letter>C</Letter></ModifyPartition>
          </ModifyPartitions>
        </Disk><WillShowUI>OnError</WillShowUI>
      </DiskConfiguration>
      <ImageInstall><OSImage>
        <InstallFrom><MetaData wcm:action="add"><Key>/IMAGE/INDEX</Key><Value>1</Value></MetaData></InstallFrom>
        <InstallTo><DiskID>0</DiskID><PartitionID>3</PartitionID></InstallTo><WillShowUI>OnError</WillShowUI>
      </OSImage></ImageInstall>
      <UserData><AcceptEula>true</AcceptEula><FullName>VaultSync QA</FullName><Organization>VaultSync QA</Organization></UserData>
    </component>
  </settings>
  <settings pass="specialize">
    <component name="Microsoft-Windows-Shell-Setup" {base}><ComputerName>VAULTSYNC-QA</ComputerName><TimeZone>UTC</TimeZone></component>
  </settings>
  <settings pass="oobeSystem">
    <component name="Microsoft-Windows-International-Core" {base}>
      <InputLocale>en-US</InputLocale><SystemLocale>en-US</SystemLocale><UILanguage>en-US</UILanguage><UserLocale>en-US</UserLocale>
    </component>
    <component name="Microsoft-Windows-Shell-Setup" {base}>
      <OOBE><HideEULAPage>true</HideEULAPage><HideOnlineAccountScreens>true</HideOnlineAccountScreens>
        <HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE><ProtectYourPC>3</ProtectYourPC></OOBE>
      <UserAccounts><LocalAccounts><LocalAccount wcm:action="add"><Name>FixtureQA</Name><DisplayName>VaultSync QA Fixture</DisplayName>
        <Group>Administrators</Group><Password><Value>{password}</Value><PlainText>true</PlainText></Password>
      </LocalAccount></LocalAccounts></UserAccounts>
      <AutoLogon><Username>FixtureQA</Username><Enabled>true</Enabled><LogonCount>4</LogonCount>
        <Password><Value>{password}</Value><PlainText>true</PlainText></Password>
      </AutoLogon>
      <FirstLogonCommands><SynchronousCommand wcm:action="add">
        <Order>1</Order><Description>Create and verify disposable fixture</Description><CommandLine>{setup}</CommandLine>
      </SynchronousCommand></FirstLogonCommands>
    </component>
  </settings>
</unattend>
""")
    iso = ROOT / "answer.iso"
    qa.run("genisoimage", "-quiet", "-J", "-r", "-o", str(iso), str(folder))
    return iso

def sata_disk(path, fmt):
    if not path.is_file() or path.is_symlink() or not path.resolve().is_relative_to(ROOT):
        raise ValueError("Refusing a non-fixture Windows disk")
    return ["-drive", f"if=none,id=windisk,file={path},format={fmt},discard=unmap,detect-zeroes=unmap",
            "-device", "ide-hd,drive=windisk,bus=ide.0"]

def observe_source_guest(guest):
    expected = "vaultsync ntfs source ready"
    seen = set()
    screens = (
        (r"is this right", "Yes"),
        (r"right keyboard layout", "Yes"),
        (r"add a second keyboard", "Skip"),
        (r"connect you to a network", "I don't have internet"),
        (r"there.?s more to discover", "Continue with limited setup"),
    )
    deadline = time.monotonic() + 1500
    while time.monotonic() < deadline:
        if guest.process.poll() is not None:
            raise RuntimeError("Windows rebooted during setup")
        words = guest.words()
        screen = " ".join(row["text"] for row in words)
        (qa.EVIDENCE / f"{guest.name}-last-screen.txt").write_text(screen)
        if expected in screen.lower():
            return
        for pattern, button in screens:
            if pattern not in seen and re.search(pattern, screen, re.I):
                guest.click(button)
                seen.add(pattern)
                print(f"{guest.name} completed an offline setup screen", flush=True)
                break
        time.sleep(3)
    raise RuntimeError("Windows did not reach its disposable fixture marker")


def verify_windows_boot(label, disk, fmt):
    marker = "VAULTSYNC NTFS BOOT VERIFIED"
    # The Windows guest has one disk and a new UEFI variable store.
    with qa.Guest(label, sata_disk(disk, fmt), windows=True) as guest:
        observed = guest.wait_screen("desktop", rf"Recycle\s*Bin|{marker}", 480)
        if marker not in observed.upper():
            try:
                guest.wait_screen("marker-verified", marker, 80)
            except RuntimeError:
                if guest.process.poll() is not None:
                    raise
                # Explorer and its desktop may appear after the edition watermark.
                guest.key("meta_l", "r")
                guest.wait_screen("run-dialog", r"Type the name of a program|folder, document", 30)
                command = r"C:\VaultSyncQA\verify.cmd".lower()
                for char in command:
                    if char == ":":
                        guest.key("shift", "semicolon")
                    else:
                        guest.key({"\\": "backslash", ".": "dot"}.get(char, char))
                guest.key("ret")
                guest.wait_screen("marker-verified", marker, 120)
        if guest.process.wait(timeout=120) != 0:
            raise RuntimeError("The Windows fixture did not shut down cleanly")


def prepare_windows():
    windows = ROOT / "windows-evaluation.iso"
    if qa.sha(windows) != WINDOWS_ISO_SHA256:
        raise RuntimeError("Windows evaluation ISO differs from the known fixture input")
    answer = answer_disk()
    disk = ROOT / "windows-provision.qcow2"
    qa.run("qemu-img", "create", "-f", "qcow2", str(disk), str(WIN_SIZE))
    vars_file = ROOT / "windows-source.vars"
    sata = sata_disk(disk, "qcow2")
    optical = []
    for label, path, port in (("install", windows, 1), ("answer", answer, 2)):
        optical += ["-drive", f"if=none,id={label},file={path},media=cdrom,format=raw,readonly=on",
                    "-device", f"ide-cd,drive={label},bus=ide.{port}"]
    with qa.Guest("windows-setup", sata + optical, boot_order="d", firmware=vars_file, windows=True) as guest:
        try:
            # The firmware prompt is brief. Send the key from the serial
            # observation before running any screen capture or OCR.
            guest.wait_serial("Press any key to boot from CD or DVD", 75, poll_interval=.1)
            guest.key("spc")
            deadline = time.monotonic() + 1100
            while guest.process.poll() is None and time.monotonic() < deadline:
                serial = guest.serial.read_text(errors="replace")
                if "UEFI Interactive Shell" in serial:
                    raise RuntimeError("The installer boot prompt expired")
                time.sleep(2)
            if guest.process.poll() != 0:
                raise RuntimeError("Windows Setup did not complete its initial stage")
        except RuntimeError:
            if guest.process.poll() is None:
                guest.rpc("screendump", {"filename": str(guest.ppm)})
                shutil.copyfile(guest.ppm, qa.EVIDENCE / "windows-setup-failure.ppm")
            raise
    for attempt in range(4):
        with qa.Guest(f"windows-provision-{attempt}", sata + optical, firmware=vars_file, windows=True) as guest:
            try:
                observe_source_guest(guest)
            except RuntimeError:
                if guest.process.poll() == 0:
                    continue
                raise
            if guest.process.wait(timeout=95) != 0:
                raise RuntimeError("Fixture Windows did not shut down cleanly")
            break
    else:
        raise RuntimeError("Windows unattended setup reached no fixture desktop")
    source = ROOT / "source.raw"
    qa.run("qemu-img", "convert", "-O", "raw", str(disk), str(source))
    qa.run("sgdisk", "--verify", str(source))
    overlay = ROOT / "source-boot-check.qcow2"
    qa.run("qemu-img", "create", "-f", "qcow2", "-F", "raw", "-b", str(source), str(overlay))
    verify_windows_boot("windows-source-boot-check", overlay, "qcow2")
    return source

def main():
    source = ROOT / "source.raw"
    if sys.argv[1:] == ["prepare"]:
        prepare_windows()
        return
    if not source.is_file() or source.is_symlink():
        raise RuntimeError("The sealed Windows source fixture is required")
    target, original, count = qa.recover(source, WIN_SIZE)
    receipt = {"profile": "uefi-gpt-ntfs-512", "sourceCommit": "b38a0a418742f2de46048bf30ee6206fede4ccaf",
        "mediaSha256": qa.sha(qa.MEDIA), "initialDiskSha256": original, "targetByteCount": count,
        "fixtureSha256": FIXTURE_HASH.lower(), "restoredBytesComparedBeforeBoot": True}
    (qa.EVIDENCE / "windows-disk-compare.json").write_text(json.dumps(receipt, indent=2) + "\n")
    verify_windows_boot("windows-restored-target-only", target, "raw")
    receipt["targetOnlyColdBootMarker"] = "VAULTSYNC NTFS BOOT VERIFIED"
    receipt["cleanGuestShutdown"] = True
    (qa.EVIDENCE / "release-recovery-windows-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")

if __name__ == "__main__":
    main()
