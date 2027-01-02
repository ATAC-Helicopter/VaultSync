# Installed recovery entry — VS-1907 / #495 and VS-1906 / #494

Implementation contract for the separate media-only host/controller. This does
not qualify a recovery image, support profile, publisher signature or beta.
The read-only `VaultSync.DiskWorker` role and inspection format stay unchanged.

## Executable boundary

The fixed recovery service starts `VaultSync.RecoveryHost` directly as root.
The host admits its installation and boot context before mutable setup, launches
a fixed native trampoline and admits only that exact nonroot controller process.
It then joins the kernel-bound channel to `LinuxRecoveryWorkerOperation` and
`LinuxRecoverySupervisor`; the original native review still requires the
independent physical-console action. Automatic controller acknowledgment is
correlation, never human or device authorization.

The trampoline has no caller-selected executable, UID or filesystem path. It
clears inherited descriptors and environment, removes groups/capabilities, sets
all user/group IDs to 60999, enables no-new-privs, creates a separate session and
executes only the installed controller. Console, target and storage descriptors
must not reach that process. The controller opens image files read-only as its
own user; the privileged host never opens its requested image paths.

The installed controller supports a headless console and a graphical mode.
Both use the same Core recovery client, with the mode set when staging the
recovery installation. The ordinary desktop can verify an image, prepare a
selection for the offline wizard and write a preassembled USB image on supported
hosts. The offline recovery host owns system-disk writes.

## Installation and boot admission

`recovery.installation.json` identifies schema 1, role
`offline-recovery-media-v1`, RID `linux-x64`, exact source commit, console culture,
PID 1 systemd executable hash and sorted closure records. Bounds are 1 MiB manifest,
2048 files, 64 MiB per file and 1 GiB total. Unknown/duplicate fields, aliases, missing
runtime/Core/role files, writable ancestry or differing Core binaries refuse.
The host/controller, unchanged isolated reader, native launcher, boot unit and
catalogs are one source-bound closure. This local closure check is not publisher
provenance; final media/assets still require the release signing policy.

Admission combines actual root credentials, direct systemd parent, matching held
executable/build/role, initial UID mapping, shared PID 1 mount/network namespaces,
read-only root/install mounts and globally quiescent network interfaces. A marker,
UUID, supplied boolean or private namespace cannot stand in for these facts.
The selected service explicitly avoids private mount/network namespaces; a
private network can otherwise imply a private mount namespace and change `/sys`.
See [systemd's namespace semantics](https://www.freedesktop.org/software/systemd/man/258/systemd.exec.html).
Native measurements must prove the installed unit and admission agree.

The worker/media producers reject executable `VaultSync.Core.dll` inputs in every
role before executing build identity probes or creating an installation. The
inspection broker requires the caller's Core assembly to be a non-executable
regular file; matching bytes alone do not make incompatible file modes usable.
This check does not alter installed admission or repair existing image permissions.

The fixed graphical display disables X11 idle blanking and DPMS so long-running
recovery progress remains visible without keyboard or pointer input.
The display unit waits up to 20 seconds for a primary DRM character device
before starting Xorg. This covers slow kernel graphics initialization while
keeping a missing display device a bounded startup failure.

The experimental standalone Linux x64 disk boots through the removable UEFI
path into a read-only ext4 root. Writable operating-system state lives in
tmpfs. The graphical recovery service starts at boot and owns VT1 for overwrite
confirmation. The image contains no fixture login or serial autologin. Build
and review an image from trusted, pinned distribution inputs before delivery.

The candidate binds scratch and the shared export to separate explicit
filesystem UUIDs. It currently expects both ext4 mounts to be writable for
admission, including the export mount used by the read-only image catalog. In
qualification, expose the export through a disposable writable overlay and
keep the original backing file read-only to the guest. The read-only media
root and device admission checks stay in force. The image made for this fixture
contains its volume UUIDs.

The builder takes the explicitly selected scratch and export filesystem UUIDs
from the operator. Check that they identify the dedicated, separate volumes
and each occurs once among the attached disks. Prepare scratch and export
ownership and permissions as documented in [offline capture](RECOVERY_CAPTURE_1.9.md).
When reusing scratch after capture, allow for its retained original plus a
full staged copy of the image being restored. Before starting restore, verify
that scratch still has at least the full image capacity and space for filesystem
overhead, metadata and the restore journal. The verified export copy occupies
its own volume.
Use a private directory with the trusted `installation/` from
`scripts/stage_recovery_host.py`. For both operations on one medium, stage
`installation/` in `capture` mode and `restore-installation/` in
`graphical` mode from the same source commit, runtime and locale. On boot,
VaultSync waits for an explicit choice between **Create disk image** and
**Restore disk image**. Each option starts its own independently admitted,
read-only root. A workspace with only `installation/` builds the original
single-operation medium.

```sh
bash "$vaultsync_checkout/packaging/recovery/build-debian-media.sh" \
  "$local_debian_image_id" "$scratch_uuid" "$export_uuid"
```

Pass the full local image ID from the Debian recipe below. The Linux x64
builder uses rootless Podman, Python 3, `uuidgen`, e2fsprogs, dosfstools, mtools
and GPT fdisk. It verifies the ext4 root and GPT before creating
`recovery.raw` and prints its SHA-256. A fresh workspace is required for a
second build. The builder operates on regular image files and leaves the
operator's scratch and export volumes to the boot environment.

To inspect the boot files separately, use the same configuration generator.

```sh
python3 scripts/recovery_boot_config.py \
  --root-uuid "$media_root_uuid" \
  --scratch-uuid "$scratch_uuid" \
  --export-uuid "$export_uuid" \
  --kernel-release "$kernel_release" \
  --output "$new_boot_config_dir"
```

Root staging places
`fstab` in `/etc` and `grub.cfg` in `/boot/grub` inside the offline image. Both
refer to the chosen root, which must already have passed its offline
filesystem check before the medium is sealed. The generator neither opens nor
formats devices. For combined media the first root's EFI loader uses the menu
with both root UUIDs. The second root has a separate UUID and mount table.

Run `scripts/assemble_recovery_disk.py` from the private build directory
containing `esp.fat` (256 MiB) and the checked `root.ext4`. It creates
`recovery.raw` there as a new 512-byte-sector GPT image. Supply the two
partition SHA-256 digests from the build record and three distinct GPT GUIDs
for the disk and its partitions. These GUIDs are separate from the filesystem
UUIDs in the boot configuration. Record the input hashes, GUIDs and version of
the pinned `sgdisk` binary used by the builder. The assembler refuses mismatched
inputs and passes only parsed, canonical GPT UUIDs to `sgdisk`. It exposes the
new image after the payloads and partition table have been written. The EFI
partition must already contain the removable x64 UEFI loader configured for
the chosen root filesystem.

The x64 Debian recipe is in `packaging/recovery/Debian.Containerfile`. Build
it rootless with Podman, with pulling disabled after resolving its pinned base
and a read-only CA bundle at `/run/build-ca.pem`. It verifies the signed main
and security archive metadata against two pinned digests before installing
packages and records the selected package versions. The snapshots fix the
inputs. Independently built filesystem timestamps can still differ.

Run `sh /inputs/stage-debian-root.sh` inside a disposable container from that
build with `--network none`. Mount only the build inputs and output directories.
The read-only `/inputs` contains `installation` from the recovery stager,
`boot-config` from the generator above and a copy of
`packaging/recovery/stage-debian-root.sh`. The writable `/output` receives
`recovery-root.tar` and `BOOTX64.EFI`. The staged systemd hash must match the
Debian input. The graphical closure also binds Xorg and includes the display
unit. The capture closure uses its fixed console unit. The installed unit
paths match the immutable installation checks at boot.

Extract the tar with numeric owners in a rootless user namespace, and create
the empty `dev`, `proc`, `sys` and `run` mountpoint directories. Build the ext4
partition as a regular file with the configured root UUID, then check it
offline. Create the second regular file containing the 256 MiB FAT32 EFI
partition and put the loader at `/EFI/BOOT/BOOTX64.EFI`. Hash those two files
before GPT assembly. Release asset signing and qualification of the final
image remain separate.

The host checks the launched controller's actual executable/Core, exact kernel
credentials, process lifetime and zero privilege state. The controller checks
its immutable installation, root-owned rendezvous and actual kernel parent/peer;
it does not assume that a nonroot process can inspect root `/proc` executable
links. An adversarial root process is outside this unprivileged-controller threat
boundary. Installed media provenance remains a separate gate.

## Ownership and failure

An exclusive boot-service owner prevents a duplicate from canceling the active
operation. Child processes belong to a verified delegated controller cgroup;
cleanup before connection must not signal a potentially recycled numeric PID.
Cancellation closes/drains the owned channel, child and restore resources, and
preserves the actual outcome rather than inventing completion.

Each operation creates a fresh root-private directory on the fixed ext4 store.
Existing operation paths are never adopted. After confirmed success/cleanup,
source-bound local evidence must persist before removing only proven-owned,
regenerable staging through held no-follow identities. Failure/interruption or
uncertainty retains staging/journals with a bounded reservation policy. Aliases,
unexpected entries and uncertain cleanup prevent a clean result; original image
files and backup permissions are never changed.

## Remaining qualification

The source-bound component receipts below measure readonly-root boot, source/role
admission, exact-child/cgroup cleanup and retained storage on tiny synthetic
disks. Full OS/profile/fault and final media/package loops remain unqualified.
Catalog admission for English/Italian is not general font qualification; the
active Cocoa frame demonstrates only the English console. Graphical consent
and other locale/platform rendering remain open.

Root-private images created by earlier capture paths may not be readable by the
dedicated controller user. Report access denial honestly. A reviewed source-handle
broker or export policy is still required for that complete capture/restore loop;
never repair it by chmod on an original backup or privileged opening of a GUI path.

Keep both owners open/In progress and #736 draft until their actual closure
criteria pass. No ordinary desktop elevation, host-device test or release
publication follows from adding the executables or passing a build.

## Component checkpoint — 2026-10-29

Host/controller Release builds pass with warnings-as-errors. The five focused
C# classes pass 34 tests and the producer passes six tests. Unrelated local suites
and repeated localization checks were skipped because no visible strings changed.
These checks do not exercise native admission or deletion. See the
[source-bound receipt](release-evidence/1.9-recovery-entry-2026-10-29.json).

## Teardown follow-up — 2026-10-29

The first installed-entry consent probe reached verified restoration and persisted
its final staging-cleanup receipt, but the service then exited 74. This run remains
failed evidence. The serviced runtime automatically removes directly bound Unix
socket paths on disposal; the subsequent identity check therefore saw its own
missing socket. A delegating endpoint now preserves the exact Unix address while
leaving pathname deletion exclusively to held-parent, identity-checked cleanup.
It also prevents automatic deletion of an unexpected replacement. Cgroup lifetime
checks and timeouts are unchanged. See the
[serviced runtime implementation](https://github.com/dotnet/runtime/blob/v10.0.13/src/libraries/System.Net.Sockets/src/System/Net/Sockets/Socket.cs#L3185).

Eight affected tests pass on macOS, including three real socket regressions.
Their POSIX pathname branches are explicitly limited to Linux/macOS; Windows API
availability does not qualify these filesystem semantics. No unrelated suite was
repeated. A new exact-source installed consent probe is required before declaring
this teardown repaired natively.

## Installed component evidence — 2026-10-29

The repaired source `856ba6069e0d8b8de2fa15a430b89efd1618edd3` passes the
installed consent probe: real readonly-root admission, fixed nonroot controller,
physical VT review, synthetic keyboard confirmation, 64 KiB write/read-back,
retained completion evidence, current staging removal and service/QEMU exit 0.
The independent target hash changes from zero-filled bytes to the expected image;
the socket and controller subgroup are absent afterward. A separate no-input
probe retains its failed staging with zero writes and no execution/journal,
unchanged target and clean controller/socket shutdown. Its expected cancellation
exit is 124; the collector's initial 74 expectation remains a recorded assertion
failure, corrected by an exact-review/source offline audit without rerunning the
VM. Both role runtime audits pass the 10.0.13 minimum.

These use synthetic input and a tiny golden GPT image, not an installed OS or
observed human consent. New headless framebuffer captures remain incomplete even
with delayed capture; active-display rendering and graphical recovery stay open.
The earlier complete real frame is retained privately with its actual source and
scope. It is not final-source visual qualification. See the
[native receipt](release-evidence/1.9-installed-recovery-entry-2026-10-29.json).

The targeted active-display follow-up uses the same installed source and owned
VM, with Cocoa graphics instead of the headless backend. Its full English review
frame is readable and captured for private editorial use. The no-input timeout
returns the expected 124 directly, leaves the target unchanged and cleans the
socket/controller; the fresh failed stage remains retained. QEMU exits normally.
The native app connector could not select the standalone executable, so this is
actual framebuffer/rendering evidence, not native-window accessibility coverage.
Headless captures remain a laboratory limitation; other fonts/locales, the
Avalonia wizard and final media/profile rendering remain open.

## Isolated CI storage scope

The hosted follow-up repairs two unreachable nullable cleanup calls in the
nonroot source opener. The already-opened metadata stream still closes if
opening the payload fails. The successful source/peer/operation path and all
production admission checks remain unchanged.

Real storage-lifecycle coverage uses a separate Linux CI fixture. Its launcher
creates fresh owned scratch data, then confines the required test class in new
mount/PID namespaces. A private tmpfs hides `/srv`; an owned ext4 directory is
bound at the fixed store path. The original proc view is retained read-only to
check actual outer namespace identity after the inner proc remount. Kernel UID,
mount, filesystem and inode proofs are required before test storage creation;
a request flag alone cannot enable privileged filesystem operations.

The fixture runs only existing compiled storage tests, with a clean privileged
environment and bounded process lifetime. It requires executed-case evidence,
TRX and covered `StorageLease.Create`/`Complete` ranges in the Microsoft report.
Sonar imports both independently validated original managed reports; existing
thresholds and production-source inclusion remain unchanged. See
[Microsoft's coverage collection and merge interface](https://learn.microsoft.com/en-us/dotnet/core/additional-tools/dotnet-coverage).

This checks real artifact ownership, receipts, retention and cleanup on synthetic
files. It does not execute the recovery host, open a block device, qualify media
or replace the installed native probes above. The actual hosted outcome must be
recorded separately; adding a fixture is not a passing native test result.

The local follow-up checkpoint executes 35 test rows but initially exits1 because
an xUnit assertion-style warning is treated as an error. After the equivalent
Ordinal `Assert.StartsWith` correction, only the affected exact class is rerun:
one row passes with exit0. Linux-specific helper/storage bodies are not executed
on macOS. Shell syntax passes and the wrapper refuses macOS before creating a
results directory. The independent containment review found an abort-trap
ownership check omission, now guarded by exact directory identity and the
reviewer's verified-working-directory hardening. Hosted native execution and the
80% gate are pending; see the
[follow-up receipt](release-evidence/1.9-recovery-storage-checks-2026-10-29.json).

The first required CI fixture attempt on `d2cb475` reaches real namespace/storage
execution but fails when creating a hardlink across the scratch path and its
bind-mounted store alias. Its errno was not captured, so the earlier value is
not reconstructed. The corrected fixture places both synthetic names on the
same proved mount, with the original outside the operation. It requires real
nlink2 plus preservation of both names/bytes; future link failures include errno.
No production guard changes. Later scenarios in that failed attempt are not
counted as executed; the repaired exact-head CI result remains pending.

The repaired seven-scenario fixture passes on `e09204c`, with distinct real
mount/PID namespaces, private tmpfs `/srv`, ext4 backing and matching source/store
inode proof. The compiled checkout is `4a930b96a5962281120ac627875958ab3ad7566a`,
distinct from the analyzed PR head. Its actual namespace/TRX/Microsoft report
artifact is retained. The job then fails the existing health check on the
intermediate merged report, so no successful quality gate is claimed. A local
single-input merge reproduction preserves valid native ranges; the old job did
not archive its main/merged outputs, so their contents are not reconstructed.
The workflow now validates and imports both original reports through Sonar's
[documented multiple-report parameter](https://docs.sonarsource.com/sonarqube-server/analyzing-source-code/test-coverage/test-coverage-parameters).
It archives both inputs for diagnosis. Missing/empty input still fails before
analysis; no range data, coverage exclusions or thresholds are changed.

## Admission and liveness regression follow-up — 2026-10-30

The `264a896` scanner revision imports both independently validated original
reports. All seven isolated filesystem scenarios pass; the compiled checkout is
`025b7759af5947352c0ad083ec99d10e6f7a9b64`, distinct from the analyzed PR head.
Analysis `ed5f4cdc-f2a7-472e-977c-01ed0fd14b04` leaves only the coverage condition
red (79.4%, minimum 80%); reliability/security/maintainability are A, duplication
is 0.0% and reviewed hotspots 100%. Scanner success alone is not gate success.

The next test-only increment checks compiled fixed-role identity, real interface
flags and readonly-root observations, protected-ancestry rejection and ordinary
installation refusal without runtime/store mutation. These native assertions run
only after the existing namespace/mount/inode proof; macOS does not execute them.
Worker regressions check lifetime limits, resource disposal before cancellation
refusal, preparation refusal without review/execution, and an actual 20-second
stalled-stage status with zero durable progress and functioning cancellation.
No production or launcher code changes; no authority is supplied by test flags.
The graphical controller still needs a serialized intent/review/cancellation
boundary; the observer callback is not that interaction contract. Existing
source-access, full-media/profile and package qualification gates remain open.

The 2026-10-30 focused Release checkpoint passes 43 cases with warnings as errors.
Linux-only assertions subsequently pass in the `3ce3e8d` isolated CI fixture;
unrelated local suites and repeated localization checks were skipped. See the
[admission/liveness receipt](release-evidence/1.9-recovery-admission-liveness-2026-10-30.json).

## Serialized controller interaction

The controller client requires an explicit interaction provider. It requests
read-only image streams, a target from the worker's validated inventory, and an
acknowledgment of the exact operation/review. Only one choice may be pending.
The receive/heartbeat loop continues while a choice is open; presentation cannot
hold up a worker refusal, timeout or terminal result. Operation, observation and
review identifiers are checked again before any corresponding send. Neither a
selected target nor a review acknowledgment grants physical overwrite authority.

The provider retains ownership of all returned image streams, including late or
rejected choices. It keeps accepted streams alive until the conversation has
finished draining, then releases its own resources. Only read-only handles cross
the existing channel; the host never opens a provider-selected path. Pending tasks receive
cancellation and are drained at teardown; a late answer cannot send a new action.
Providers must finish promptly on cancellation and marshal presentation to their
own UI thread. Raw transport/native errors are not localized presentation text.

A separate interaction cancellation signal requests one graceful protocol Cancel
while continuing to receive the worker's actual refusal/outcome. A null choice
has the same meaning. The lifetime token remains the immediate abort boundary.
Cancellation is checked before consuming a choice or sending a confirmation;
completed writes/read-back and uncertain cleanup retain their actual outcomes.
The explicit headless adapter preserves the installed laboratory path; there is
no implicit automatic acknowledgment for a future graphical provider. This is
the client interaction boundary, not an installed Avalonia wizard or media/UI
qualification. The original independent physical-console supervisor is unchanged.

All 18 focused client cases pass in warning-as-error Release configuration on
macOS. Eleven new cases cover deferred choices, exact correlation, graceful
cancellation and late results/failures. These are transcript fixtures, not native
media/UI evidence; no unrelated suite or VM was run. See the
[interaction receipt](release-evidence/1.9-recovery-controller-interaction-2026-10-30.json).

## Graphical installed controller — 2026-10-30

The media controller now includes an isolated Avalonia wizard. The ordinary
desktop application remains read-only; this is not an elevation route. Image
sources are opened by admitted UID 60999 and held until client/choice drain.
The wizard uses all 19 shared catalogs, selected-culture numbers, RTL direction,
accessible labels and state-preserving language changes. Targets come only from
the validated inventory. Review acknowledgment has no physical write authority.

The stager emits schema 2 with an explicit headless/graphical mode and optional
Xorg executable hash; schema 1 remains headless-compatible. Graphical mode requires
the source-bound display launcher, boot unit and exact 19 controller catalogs.
No other nested input directory is accepted. Install the selected host template
as `vaultsync-recovery.service`, retaining its fixed cgroup identity. The separate
display unit owns VT2 and the fixed distro `/usr/lib/xorg/Xorg` executable. It uses
filesystem Unix X11 only, with TCP and abstract-local listening disabled. Distro
X11 modules/libraries, ICU and complete fallback fonts remain media dependencies.
Their actual packaging/rendering and final provenance are separate qualification.

A fresh root-owned `/run/vaultsync-recovery-display` contains a per-boot cryptographic
Xauthority record readable only by controller group 60999, plus a separate private
controller-writable temporary directory. The launcher supplies fixed display,
authentication and temporary paths after dropping privileges. Display admission
checks held immutable files, root-owned endpoint and cookie/runtime permissions;
it never inherits a desktop display or enables a caller-selected endpoint. The
native bootstrap forwards termination to its unreaped child without a lost-stop
race, waits for exit, and removes only matching owned entries. Existing or uncertain
runtime is retained and cannot be adopted on restart. No global X socket/lock is
deleted by cleanup. The unit has no automatic restart.

The physical-console reader waits for actual VT1 activation within the original
30-second review deadline, then performs unchanged context validation, input flush
and exact typed challenge. The wizard explains Ctrl+Alt+F1 and return via
Ctrl+Alt+F2. Switching terminals or acknowledging a GUI review does not authorize
an overwrite. After the actual worker outcome and storage receipt, the host keeps
the owned controller alive for the result screen until close or a 10-minute bound,
while continuing boot monitoring. Lifetime shutdown ends this presentation wait;
controller exit status cannot rewrite the worker outcome or authorize another write.

Controller Release build passes with warnings as errors after repairing one
Avalonia constructor-access error. The 112 focused client/admission/console/launch
cases and 8 producer tests pass. Both native launchers compile with strict hardened
flags on disposable Debian 13 x64. Ordinary local tests are not native GUI/media
proof. The first installed graphical/no-NIC rendering, authentication, physical
confirmation, final-window and cleanup probes remain pending. No support profile,
old root-private source access, product boot media or beta is qualified by this
component checkpoint. See the [graphical receipt](release-evidence/1.9-graphical-controller-2026-10-30.json).


## Bounded local startup diagnostics — 2026-11-04

The installed host and controller emit only fixed numeric
`VSREC1|role|phase|error` records to the local systemd journal. The launcher
accepts fd 2 only as a root:root, mode-0600, write-only FIFO; stdin/stdout still
become `/dev/null` and higher descriptors close before the controller executes.
Identity probes stay silent on stderr. No root console or storage descriptor is
passed to the controller.

The host validates canonical ASCII records before forwarding known enums, with
32-record, 32-byte-line and 4-KiB limits. Unknown, truncated, control-bearing or
raw exception text refuses; cancellation and failure close the owned input. These
records carry no paths, exception text, cookies, IDs or user content and are not
sent over the network. They never authorize disk access or replace receipts.
Installed anonymous-pipe permissions, graphical startup, authenticated X11 access
and cleanup still need exact-source VM evidence. The first graphical probe at
8c8b429 failed with no visible wizard and unchanged synthetic target; it is not
qualification.


The exact `ce55f1f` offline VM probe verifies the installed 675-file closure,
authorized X11 access (exit 0), untrusted X11 refusal and cookie-read refusal
(both exit 1). It still shows no wizard. Startup reaches controller entry 101,
then host connection cancellation and unconfirmed cleanup timeout; the controller
socket remains. No consent or receipt exists, and the 64-KiB synthetic target
hash is unchanged. QEMU exits normally. This proves the auth observations only,
not graphical operation or safe completed cleanup.

The next diagnostic increment separates manifest decode, closure enumeration,
closure hashing and boot checks with four controller-only enum markers (112–115).
The observer records fixed codes and journal monotonic timestamps. Existing
30-second connection and two-second cleanup deadlines stay unchanged pending
measured cause; no admission guard or failure retention is removed. Cleanup
waits explicitly use `CancellationToken.None` and retain their own deadlines.


## Measured startup budget correction — 2026-11-04

At `99dc624`, monotonic journal codes measure host admission at 28.97 seconds.
Controller entry reaches manifest decode and exact closure enumeration, but the
30-second combined parent-recheck/startup/admission/hello clock expires while
closure hashing is still pending. No admitted-controller marker or window exists.
This identifies an insufficient startup budget in this cold emulated environment;
it does not prove all later stages will succeed.

The current production maximum is five minutes for that entire startup boundary,
including the unchanged bounded closure (up to 1 GiB). Diagnostic messages cannot
extend it. Caller cancellation remains linked and is checked before and after
the synchronous parent recheck, before starting a child. This is a maximum, not
an expected normal startup time. All hashes, ownership, boot and peer checks stay.

Owned controller cleanup uses one independent 20-second budget for the initial
two-second grace, subgroup kill, exact process reaping and empty-group proof.
Diagnostic drainage retains a separate two-second limit. Expiry preserves failure
and uncertain paths; no catch manufactures a clean outcome. This standalone
budget is below the unit's 30-second stop limit, but whole-host stop timing and
native success still require measurement. The preceding deadline statements
describe the earlier source-bound probes.


## Actual rendering and bare-X11 focus — 2026-11-04

The source-bound fa0fea0 probe installs 675 files (manifest
`b84fe95bbd91cef46b7def742c254764b619e702e0e965141a839668576056a6`)
through unchanged stagers. It completes admission and renders actual folder and
terminal windows. The unselected image request expires; no physical approval is
sent and the 64-KiB synthetic target remains byte-identical. Screenshots remain
private. Orderly ACPI shutdown is observed, but UI-close cleanup is not qualified.

BUG-19043/#826 owns the bare-X11 keyboard-focus defect. Pinned Avalonia12.1.4
[default activation](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.X11/X11WindowModes/DefaultWindowMode.cs)
raises a window without assigning focus when no compatible window manager exists.
[Upstream22447](https://github.com/AvaloniaUI/Avalonia/issues/22447) describes this
case. The opt-in proxy is not adopted as a proven remedy: its pinned
[proxy callback](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.X11/X11WindowModes/InputProxyWindowMode.cs)
does not forward keyboard events. A controller-local focus candidate must target
only its own mapped native window, once during startup, with bounded readiness
and cancellation. It must not grab keys, switch VTs, refocus on deactivation or
change independent physical approval. Native interaction remains the acceptance
gate; headless keyboard tests prove presentation behavior only.


### BUG-19043 focus candidate

The isolated controller keeps Avalonia's default window mode. Before starting
the client protocol it opens its own connection to the already admitted fixed
X server, checks its exact managed native-window handle, root/class and mapped
state, then makes at most one focus request and confirms the server's focus.
The helper accepts Linux x64 only; its LP64 layout follows the pinned framework
ABI. Readiness polling has a five-second deadline linked to lifetime, user
cancellation and window closure. The owned X connection and closure handler are
released on every path. No keyboard grab, VT switch or deactivation refocus is
added; ordinary desktop startup and Core authority remain unchanged.

Xlib calls themselves are synchronous, as in the framework backend. A hung X
server still requires the host's overall startup deadline and owned-group stop;
the readiness deadline alone is not a native-I/O interruption guarantee. A
pre-protocol cancellation shows cancelled presentation, while the existing main
result remains failed because the runner has not executed (exit 74); no protocol
result format is changed in this repair. Six headless presentation cases pass,
including keyboard traversal/text input/acceptance. Actual X11 keyboard, physical
VT1 handoff/return and final cleanup remain unqualified on this candidate.


### Native handle correction — 2026-11-05

The initial BUG-19043 candidate incorrectly required the backend type name as
its handle descriptor. Pinned Avalonia 12.1.4
[X11Window.cs, line 190](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.1.4/src/Avalonia.X11/X11Window.cs)
constructs the public platform handle with `XID`. The corrected helper checks
that exact descriptor and a non-reserved 32-bit window identifier both initially
and before its request. It still obtains the handle only from its own Window;
representation validation supplies no independent authority.

Eighteen focused Release presentation/handle cases pass, including the original
wrong descriptor, foreign platforms, null/reserved/out-of-range handles and real
headless keyboard traversal. These replace no native focus proof. The 031e3f1
probe was stopped with an orderly ACPI request after the source mismatch was
identified; its last collected code was platform activation, with no input
interaction attempted. Preserve that unsuccessful candidate separately.


## Software-frame retention follow-up — 2026-11-05

BUG-19044/#827 tracks black content during actual bare-X11 wizard transitions.
The installed `1f6644b` probe accepts folder input and reaches destination
selection, but its redraws remain defective. After closing the controller,
the observer records no controller socket or cgroup; the host exits 74 and
retains faulted receipts with zero acknowledged bytes. The synthetic target
remains unchanged. This is input and failed-operation cleanup evidence, not a
successful restore or a qualified disk profile.

The follow-up enables retained CPU framebuffer storage only in the isolated
software-rendered recovery controller. Fixed local worker phase codes distinguish
staging, inventory, preparation and publication failures without recording paths,
exception messages or image contents. Diagnostic sink failures cannot replace the
operation's original outcome. Protocol, physical consent and disk authorization
remain unchanged. All 67 affected warning-as-error Release cases pass with no
skips. Native transition, cancellation and relaunch coverage remains incomplete;
no fresh whole-suite, media/profile or beta qualification is claimed.

The exact `caa8ebf` native probe (675-file manifest
`53baca612b83a3c43c6be138de86da3f971e8936618456aa372b7e9602dc7553`)
renders the complete folder and final windows without the preceding black content.
Selection instead fails: controller InvalidData at 69.39s, worker receive/I/O at
69.41s. No physical consent is sent. Actual Close input leads to owned-controller,
socket and group cleanup by 105.17s; observer confirms absent socket/group and an
unchanged target. The VM subsequently powers down. Selection, destination redraw,
cancel/relaunch and full recovery remain unqualified; this probe does not close
BUG-19044 or establish beta readiness.

### Sequenced native interaction — 2026-11-05

On the same installed `caa8ebf` build, a fresh no-network boot with separated
input and bounded settling confirms the exact synthetic image path, verified
staging, and a complete destination list. Cancel produces the existing protocol
Refused outcome; no disk is selected or physical consent sent. The final window
is readable, Close completes controller/socket/group cleanup by 284.46s, and
the observer confirms zero acknowledged bytes and an unchanged target. Earlier
fast-input InvalidData is not reproduced; another manual probe times out before
submission. Intermediate emulated scanout can appear incomplete while settled
frames render fully; no additional renderer patch is justified by those captures.

The separate Sonar gate for exact analyzed commit `caa8ebf` fails: security D
and new coverage 77.7%; reliability passes at A. Scanner completion does not
satisfy the gate. No threshold, exclusion or security guard changes. Physical
VT1 handoff, successful full restore, OS/media profiles, updater/packages and
protected reviews remain open. #736 stays draft; beta is not qualified.


## Fixed export image chooser — 2026-11-06

VS-1907/#495 adds a selectable list of local recovery copies from
`/srv/vaultsync-recovery-exports`, cross-referencing VS-1904/#492. Only that
preprovisioned root:60999 parent becomes0750. Export children remain0710,
files0440 and capture originals0700/0400; rendezvous/display runtime permissions
remain unchanged. The admitted nonroot controller performs bounded discovery,
never a privileged path opener. Root/held/named identity checks, exact modes,
canonical UUID names, fixed filenames, regular single-link files and length
bounds exclude unsafe candidates. Hidden workspaces are omitted; more than16
entries refuses the list. Candidate size is a discovery hint, not verification.

The list, refresh and empty/unavailable/failure states are translated in all19
locales. Selection survives language changes; cancelled and superseded refreshes
cannot replace the current screen. Advanced known-folder entry remains for
already-known accessible images. The existing source descriptors, isolated
verification, fresh destination review and independent physical authorization
remain required. No metadata parsing, new protocol, graphical capture, desktop
elevation, reboot handoff or postrestore installation is added.

This is component implementation. Actual0750 provisioning, native UID60999
listing/access/isolation and the complete capture-to-restored-OS loop remain
unqualified; earlier0710 VM receipts cannot establish these new permissions.

The guarded native storage fixture now provisions only the export parent0750,
executes the catalog as fixture root and includes a bounded, privilege-dropped
read-only helper for UID/GID60999 and an unrelated60998 identity. It checks parent
listing, child listing denial, copied-file readability and private-original
isolation. Its run-owned `/srv` ancestor temporarily permits traversal0711 and
returns to its exact original0700 mode; no runtime or host directory is changed.
These assertions require the existing genuine namespace/ext4 fixture. Ordinary
macOS/unprivileged test rows do not execute them, and the helper does not prove
that the C# catalog itself ran as UID60999.

## Installed Linux OS loop — 2026-11-10

Frozen executable source `7ac4ee5a477561ffe27f9144e778a1c30bc867be`, serviced
runtime10.0.13, completes the installed disposable3GiB Linux loop. Physical-console
capture publishes and verifies a recovery copy (421.009s). With source detached
and no network, the graphical catalog selects that copy without a typed path;
only the disposable destination is listed. Graphical review plus a fresh VT1
challenge precede all target writes. Restore writes and reads back3,221,225,472
bytes; the durable terminal record and final receipt confirm staging cleanup.
The service exits0 after622.670s and the guest shuts down normally.

A complete pre-boot comparison reports identical source and restored disk bytes.
With fresh firmware variables and only the restored target attached, UEFI boots
Debian13 to a real Xorg/xterm window. Keyboard checks observe systemd running,
ext4/partition identities, original profile and both markers; a new marker is
independently observed in serial before normal shutdown. All owned VMs exit.
See the [source-bound receipt](release-evidence/1.9-installed-linux-os-loop-2026-11-10.json).

This advances VS-1904/#492 and VS-1907/#495; it does not qualify final media or a
support profile. BUG-19044/#827 still reproduces partial black redraws; VT exposes
were needed to inspect full screens. Two earlier image-choice attempts failed
before writes and remain separate. Larger-image budgets, interruption/refusal
qualification, installed VaultSync continuity, predecessor upgrades, packages,
updater/provenance and protected reviews remain open. All profiles stay candidates;
#736 stays draft and beta1 is not published. No unrelated test suite is repeated
for this evidence-only checkpoint.

## Dirty-clip rendering candidate — 2026-11-10

BUG-19044/#827 still reproduces with retained CPU frames during the successful
installed OS loop. The isolated controller now selects Avalonia12.1.4's explicit
Skia root-clip layer workaround (`CompositionOptions.UseSaveLayerRootClip`).
It changes presentation only; recovery protocol, consent, authority and Core
remain unchanged. The affected Controller Release build passes with zero
warnings/errors. Native catalog/refresh/transition/close checks are required
before claiming this repairs the black redraws; headless tests cannot prove
X11 scanout. No new visible string or unrelated suite is involved.
