# VaultSync 1.9.0 staged disk beta program

Owner: VS-1918 / #575, with VS-1904–VS-1909 implementation and qualification.
Maintainer direction and clarification: 2026-11-05. Preparation remains
`work/1.9-roadmap-realignment`. Draft PR #736 retains the overall review, with
a separate promotion PR for the Beta 1 merge into `Dev`.

## Desktop support and staged disk support

Every beta keeps the existing Windows, macOS and Linux application support.
The stages below apply only to **disk cloning, system imaging and recovery**.
They do not make a whole desktop platform unsupported, remove its file-backup
features or change later 1.9.x release ownership. Direct-download assets remain
cross-platform; the maintainer excludes MSStore assets from this beta program.

| Milestone | Desktop application | New disk scope to qualify | Scope retained |
| --- | --- | --- | --- |
| 1.9.0-beta.1 | Windows, macOS, Linux | Linux systems on explicit GPT/UEFI ext4 profiles | Existing desktop/file-backup functionality |
| 1.9.0-beta.2 | Windows, macOS, Linux | Windows systems on explicit GPT/UEFI NTFS profiles | Qualified Linux disk scope |
| 1.9.0-beta.3 | Windows, macOS, Linux | macOS systems after an approved and measured APFS/boot implementation | Qualified Linux and Windows disk scope |

The table records the original qualification targets. Beta 3 shipped with the
measured Linux and Windows profiles. The macOS desktop and file-backup features
shipped, and APFS system recovery stayed outside the measured scope. Repairs can
require additional beta builds. Each published release records its measured
profiles and unresolved limits.

## Beta promotion through Dev — 2026-11-18

Keep #736 as the long-running release review. Once the Beta 1 source and
qualification evidence are ready, retarget #736 to `Stable` before promoting
the reviewed candidate. Open a separate promotion PR from the frozen candidate
to `Dev` and use the normal protected merge with commit history preserved.
Review the new target and diff on #736 after retargeting. `Stable` receives the
final release through its separate protected review.

Select `1.9.0-beta.1` in the canonical release and project metadata and keep
`1.8.10` as the qualified predecessor. Freeze the actual promoted `Dev` commit
for the beta cut, including that metadata. Run asset builds and draft assembly
from `refs/heads/Dev` and verify the tag, asset manifest and attestations
against that commit and ref. Create the unpublished prerelease
with `target_commitish=Dev` after verifying the tag binding. See
[release signing](RELEASE_SIGNING.md) for the asset and publication checks.
For the initial asset run use `release_channel=beta`,
`target_version=1.9.0-beta.1` and `previous_version=1.8.10` on `Dev`.
Keep Store upload off.
The earlier preparation-branch path remains available as historical tooling.
This workflow starts only after the maintainer agrees to the cut.

### Patch assets across betas

Ship the first beta of a release with full packages. Starting with Beta 2,
keep the full packages available and include patch assets for the immediately
preceding beta on each platform and architecture where the installed update
preserves user data and passes verification of the installed files and startup.
Use the full package when that upgrade path is unqualified.
For Beta 2 on macOS, use the DMG on both architectures. The published Beta 1
helper expects the prerelease string in both numeric Apple bundle version
fields and rolls back when it reads the valid Beta 2 metadata. The Beta 2
helper accepts the numeric versions bound to the full VaultSync release
identity for later updates. The asset workflow exercises the DMG replacement
on both Mac runners while qualifying the selected Windows and Linux patches.
The DMG qualification copies the bundle with macOS `ditto` to preserve
extended attributes before verifying its ad-hoc signature and starting it.
Qualify the Beta 1 → Beta 2 update against the published `v1.9.0-beta.1`
packages. Record which architecture and package type actually applied the
patch and which used the full package.

The Linux and Windows disk profiles use the **offline Linux x64 recovery
environment**. A Windows source OS is distinct from running an elevated disk
worker inside Windows. Native live capture, snapshots, encryption and Secure
Boot are not added implicitly. macOS/APFS remains excluded until its own engine,
privilege, boot and recovery contracts and measurements are complete. In
particular, no current Linux worker is claimed to support Apple Silicon recovery.

## Beta 3 preparation — 2026-11-28

Beta 3 is planned as the final beta. Its preparation retains the Linux ext4 and
Windows NTFS gates and exercises the upgrade from the released Beta 2 DMG on
both macOS architectures when patch assets are disabled. When macOS patches are
enabled, each architecture must qualify the patch against the same predecessor.
Use the full DMG for a path without patch qualification.

macOS desktop and file backups remain in scope. System recovery stays blocked
on a reviewed APFS engine, offline boot and privileges contract, followed by
source-bound capture, restore, refusal, cancellation and target-only boot
evidence for every advertised Mac profile. Native installer and updater
evidence must match the selected Beta 3 source and packages.

The Linux x64 capture and restore paths refuse recognized Apple APFS, iBoot
System Container and APFS Recovery GPT entries. The read-only GPT inspector can
still report those entries. Qualification of a Mac profile requires a separate
native path that can acquire a consistent APFS source, restore the volume group
and recover its boot state. Record the hardware family (Intel, Intel with T2
or Apple Silicon), macOS version, storage and encryption policy of the first
measured profile. Capture and restore fixtures must prove the source and target
identities and preserve source isolation. Record a successful boot from the
restored system independently of byte or file verification.

The first lab preflight is `scripts/inspect_macos_apfs.py`. From a separate
running macOS installation, pass the whole-disk identifiers of an external
unmounted APFS fixture and a blank external fixture of matching capacity and
logical sector size. The probe runs only read-only `diskutil` observations:

```sh
python3 scripts/inspect_macos_apfs.py --source disk4 --target disk5
```

The identifiers above are examples. The probe requires one unencrypted APFS
physical store with one System/Data volume group and the APFS Preboot and
Recovery volumes. It refuses mounted or unknown sources, the running system,
ambiguous identities and unsupported or nonempty targets. Output is a coarse
JSON observation without disk identifiers, names or UUIDs. It records neither
write authority nor an independent boot. The parser and refusal paths have
synthetic fixture coverage. Native observation, the capture/restore adapter
and restored-system boot evidence remain separate gates.

For an external fixture with the Apple Silicon three-container layout, add
`--apple-silicon-layout`. The probe requires distinct single-store iBoot,
system and recovery APFS containers, and checks that every observed source
volume is unmounted and reports no encryption. It refuses any source
container that resolves to the running system or destination. The output adds
the number of auxiliary containers. This is read-only topology evidence.
Physical-media admission still refuses virtual image devices.

The hosted macOS CI VM runs `scripts/smoke_macos_apfs_vm.py` for native
observation against two newly created image files. It attaches both without
mounting and in read-only mode. It checks the APFS container and volume-group
responses, verifies the physical-only preflight refuses virtual images and
detaches only image devices belonging to the run. It exercises a data-only
APFS fixture and a blank image. A positive system recovery test still requires a
dedicated macOS guest with a disposable system source and target, including a
boot from the restored target.

On 2026-11-30 the smoke passed in a local Intel QEMU guest running macOS
15.8.3 (24H241). The guest observed the data-only APFS container, reported no
system volume group, refused both virtual images in the physical-source
preflight and detached the test images. A locally built QA app also opened
on this guest and displayed the usage notice and Disk Recovery page.
This provides native command and desktop evidence for the virtual lab only.

The same Intel guest also completed a full 64 GiB disk round trip using
`qemu-img`. After a clean shutdown, both logical disk comparisons passed:
source to capture and capture to restored target. A separate VM with fresh
firmware variables and OpenCore booted the independent restored disk with the
source and installer detached and guest networking disabled. Login succeeded,
the marker and VaultSync executable SHA-256 matched, and macOS verified both
APFS System and Data volumes with exit code 0. The restored VaultSync QA
application opened and responded to navigation. This evidence covers the
QEMU laboratory workflow. Qualification of the product recovery adapter
and Mac hardware profiles remains open.

### Apple Silicon VM round trip

Use a dedicated Apple Silicon macOS host and a disposable, cleanly shut down
Tart guest with a standalone raw disk. The source and restored guest use
separate Tart homes. Add a known marker and the arm64 QA app before shutting
down the source, and record the two SHA-256 values independently. The
[lab preparation script](../scripts/prepare_macos_arm64_roundtrip.py) exports
the guest, imports it into a new Tart home, and compares the raw disk,
auxiliary boot storage and platform configuration before boot:

```sh
python3 scripts/prepare_macos_arm64_roundtrip.py \
  --source-home /path/to/source-tart --source vaultsync-lab-sequoia \
  --output /path/to/new-roundtrip
```

To run capture and restore in separate workspaces, export the stopped guest
with `--capture-only` and give that output directory to `--restore-from`:

```sh
python3 scripts/prepare_macos_arm64_roundtrip.py \
  --source-home /path/to/source-tart --source vaultsync-lab-sequoia \
  --output /path/to/new-capture --capture-only
python3 scripts/prepare_macos_arm64_roundtrip.py \
  --restore-from /path/to/new-capture --output /path/to/new-destination
```

The capture directory contains the Tart archive and the original component
fingerprints. Restore uses this trusted lab archive without reading the original
VM, checks available space on the destination volume, verifies the archive
digest before import and compares the restored components before writing the
read-back receipt. For the boot step, use the restored output directory and keep
the original guest stopped.

The receipt covers read-back only. Keep the source shut down and launch the
restored guest using Tart with `run --net-fd` support:

```sh
python3 scripts/prepare_macos_arm64_roundtrip.py \
  --source-home /path/to/source-tart --source vaultsync-lab-sequoia \
  --output /path/to/new-roundtrip --boot-restored
```

The launcher verifies both stopped guests and compares their disk,
auxiliary storage and platform configuration with the read-back receipt.
It starts only `restored-arm64` from the separate Tart home, with no additional
storage or shared folders. Its network socket has no packet relay.

Save private screenshots of the observed arm64 login and verification of the
APFS System and Data volumes. Compare the marker and app hashes, then open
VaultSync and capture the UI check. Shut down the guest from macOS.
Keep the native boot and application evidence separate from the preparation
receipt. The VaultSync APFS adapter and physical Mac profiles require their own
qualification.

On 2026-12-26, a macOS Ventura 13.7.4 arm64 guest completed a data-disk
capture and restore using macOS `hdiutil`. The 46 MiB APFS disk matched
its restored logical read-back, and the marker was verified on the mounted
read-only restore. The same guest refused a deliberately truncated capture
without creating an output disk or changing the earlier restore.
A separate local APFS clone of the stopped guest's
50 GB system disk, auxiliary storage and VM configuration was verified
and cold-booted. The VaultSync 1.9.0-beta.3 dashboard appeared on both
the source and restored guests. The
[lab receipt](release-evidence/1.9-macos-arm64-apfs-vm-2026-12-26.json)
binds the disk and screenshot hashes. The VaultSync APFS capture and
restore adapter remains a separate release gate.

On 2026-12-26 the [Apple Silicon lab](https://fglabs.dev/devlog/vaultsync-190-apple-silicon-recovery-tests)
recorded a matching whole-disk SHA-256 on a restored 48.2 MB APFS data image
and refused a truncated image without creating a target. A separate Ventura
guest cold-booted from the restored system disk with the original disk and
archive detached. The data test used macOS tooling and the VM used a local APFS
clone. The reviewed VaultSync adapter and physical-hardware qualification
remain open under [#497](https://github.com/ATAC-Helicopter/VaultSync/issues/497).

## What must work before the first disk beta

Beta 1 must deliver the actual Linux user workflow: acquire an eligible offline
source, capture and verify a complete image, identify source/output/destination
safely, boot independent recovery media, restore with explicit exact-device
confirmation, then verify contents and boot the restored system. A lab harness
calling an otherwise unreachable Core API is not delivered capture functionality.
Pure planners, tiny GPT fixtures, unit tests and a visible page cannot replace
this installed product workflow or qualify an operating-system profile.

For every advertised profile, retain source-bound Capture → Validate → Boot →
Restore → Validate measurements and destructive-refusal/cancellation evidence.
At least one real Linux profile must be qualified for beta 1. Candidate profiles
remain candidates; unsupported combinations refuse before destructive work.
The existing executable qualification gate remains mandatory and unchanged.
The Beta 2 asset workflow requires retained qualification for both Linux ext4
and Windows NTFS. Start the Windows qualification with `uefi-gpt-ntfs-512`
using a disposable Windows x64 VM installed in UEFI mode with a GPT disk and
unencrypted NTFS. Disable guest Fast Startup, shut down cleanly, and retain a
test file and its SHA-256 before booting the offline Linux recovery medium.
Use a separate blank virtual target with matching sector geometry. Validate
the restored bytes before the first Windows boot, detach the original disk,
then verify Windows starts, accepts desktop input, and still has the test
file. Bind the five measured records to the exact media and build, and record
the required refusal and cancellation evidence separately.

The Windows 10 Enterprise LTSC 2021 VM qualified `uefi-gpt-ntfs-512` on
2026-11-20. The restored disk matched the offline source before Windows boot,
and the target-only boot retained the fixture and its SHA-256. The same media
refused a read-only destination with zero writes, and a separate capture was
cancelled before copying. See the [Windows recovery receipt](release-evidence/1.9-beta2-windows-ntfs-512-loop-2026-11-20.json).

Later betas add qualified profiles without dropping previously supported ones.
Physical hardware breadth remains a stable gate, separate from the explicitly
measured disposable-VM beta scope.

All stages also require real cross-platform desktop/package checks, predecessor
1.8.10 update/data-preservation checks (retaining 1.8.9 regression coverage), beta-channel discovery, exact-source
provenance and asset signatures, privacy/localization compliance, a passing
separate Sonar quality gate and protected release reviews. Neither the staged
schedule nor urgency waives these shared gates. The existing release workflow
and signing/updater names and schema remain authoritative. Do not merge #736
merely to make an updater discover a beta: follow RELEASE_SIGNING.md.

## Recovery evidence and semantic limits — 2026-11-11

Use the [scope/qualification contract](RECOVERY_EVIDENCE_SCOPE_1.9.md)
when reviewing every proposed supported disk profile. Keep payload integrity,
independent destination write/read-back and **target-only restored OS boot**
as separately evidenced steps, including the actual offline boot environment,
build, source/repository disconnection, scope, timestamp and refusal outcomes.
A hash does not prove bootability. A successful boot does not prove arbitrary
database/application correctness or real-hardware continuity.

The 2026-11-10 disposable 3 GiB Debian GPT/UEFI/ext4 loop is genuine
installed-system evidence for that fixture only. It is **not** an admitted
beta.1 profile or a substitute for native UI/media, capacity/interruption,
application/configuration continuity, physical-hardware or shared
quality/package/upgrade/provenance/review gates. Preserve the existing 80%
coverage requirement. The staged Windows/macOS recovery implementations still
need separate evidence; every beta retains desktop support on all three OSes.

The first beta is **not** required to run an arbitrary restored image
automatically in a user-facing VM. Laboratory VM boot tests are permitted
within the existing qualification gate; optional recurring VM drills and
explicitly consented, app-specific probes belong to later 1.9.5 assurance
design. Never treat non-execution of arbitrary application tests as a
failure of bytes, and never report those tests as passed. Describe such
claims as "not tested/unsupported" with separate scope and explanation.

## Current execution order

1. Connect production offline capture to the admitted recovery entry. Preserve
   private captured originals; define a reviewed descriptor/export boundary so
   the nonroot controller can subsequently restore a product-created image.
2. Finish Linux graphical/independent-console handoff, source/output physical
   separation, cancellation and truthful terminal/cleanup behavior.
3. Execute a real Linux OS/profile loop and independent-media qualification in
   owned disposable guests with a bounded workspace; never use host disks.
4. Complete shared security/coverage, packages, updater and provenance gates;
   only then cut the exact beta identity and publish qualified assets.
5. Add Windows then macOS disk implementations and their measured profiles,
   keeping all three desktop applications supported throughout.

## Relationship to earlier requirements

This maintainer instruction supersedes the earlier requirement that **beta 1**
contain all operating-system disk implementations at once. It does not remove
1.9.0 features from final delivery, declare any profile qualified, relax data
safety, or reinterpret old evidence. All three disk stages remain 1.9.0 work;
compression research stays secondary and later 1.9.x features keep their owners.
