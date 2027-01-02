# Installed offline capture — VS-1904 / #492

Status: implemented component, not yet native/profile qualification.
Preparation: PR #736, `work/1.9-roadmap-realignment`, 1.9.0.

## Entry and operator flow

Recovery media can select the fixed `capture` mode during staging. The producer
binds the capture unit and mode into the same immutable installation closure.
The internal RecoveryHost accepts only its fixed `--capture` role after full
installed-host admission. This is not a desktop elevation command; arbitrary
arguments, paths or an ordinary application launch do not grant disk access.
The existing headless/graphical restore entry and wire protocol remain separate.

The operator uses the actual VT1 console. It lists eligible offline read-only
whole disks, their capacities and sector geometry. Capture requires the exact
source name and fresh operation challenge; blank input cancels, Ctrl+C interrupts,
and the prompt expires. No source or destination name arrives from a network
request. The warning explains that raw images include unused sectors and deleted
data. The source remains kernel-read-only and is never opened for writing.

A fresh inventory and installed boot identity are rechecked before capture.
The held output filesystem must resolve to one unique physical disk distinct
from the source; unknown, stacked, ambiguous or same-source ancestry refuses
before any output directory or allocation. The fixed output parent is
`/srv/vaultsync-recovery/captures`, already provisioned root:root0700 on ext4 by
the trusted media assembly. Runtime capture does not adopt an unknown parent,
create a repository on an arbitrary GUI path, or format any disk.

The source copy uses existing complete-image sealing, isolated inspection,
readback and create-only publication. Existing images are never overwritten.
The read-only inspection worker sets its deadline from the validated payload
length, with a two-minute floor and a 24-hour ceiling. GPT-only inspection
retains its fixed deadline. A timed-out content inspection leaves the capture
unverified and prevents export. A verified capture records the actual compiled
version and source commit. Failure, cancellation and publication uncertainty
remain distinct. A partial image is not a usable completed backup. Terminal statuses and empty-source/cancel states
are translated in all19 maintained catalogs with the selected console culture.

## Durable result and host health

The exact capture assessment remains independent of result-screen I/O and boot
monitor cleanup. A failure after verified publication does not relabel the
stored image as never published or interrupted. It can still produce host exit74;
that is not a claim of healthy admission/cleanup. Result display has its own
10-second deadline, so a cancellation racing the commit does not erase the
publication result or block the service indefinitely. Pre-publication admission
failures remain fail-closed. PublicationUnconfirmed is never promoted to success.

## Local inspection failure evidence

The capture host records one best-effort `VSINS1` numeric line after isolated
inspection. It contains a fixed phase, outcome and error category, bounded elapsed
milliseconds, a worker exit code observed before parent cleanup (or unknown), and
bounded broker read-call/byte counts. It contains no paths, image metadata,
exception text, raw stderr, process identifiers or persistent identifiers. This
is local technical evidence; it is not connected to product diagnostic sending.
A diagnostic sink failure cannot replace the capture result.

The worker wire format, empty-stderr requirement and publication barriers stay
in place. After the full-image request has been validated, the worker and parent
allow elapsed time at 16 MiB per second with startup overhead and a 24-hour cap.
The child retains a separate CPU ceiling calculated at 32 MiB per CPU second
and capped at 12 hours. Both keep the 120-second floor. GPT-only inspection keeps
its fixed limits. The child still retains its memory, descriptor, identity and
system-call restrictions. A refused or timed-out readback does not publish an
image.

## Image access and remaining integration

Published originals remain root-private0400 files inside0700 directories.
The installed capture path now reserves a separate local-interface copy before
capture, under the fixed preprovisioned ext4 export root
`/srv/vaultsync-recovery-exports` (root:60999 mode0750). Both repository ancestry
checks precede any directory creation or reservation. The existing capture
transaction independently reserves its payload too; insufficient space refuses
before capture starts.

A fresh hidden0700 workspace uses the existing create-only native transaction.
The copy is sealed and inspected independently, matching the original image,
capture, generation, manifest, length and hashes. Held and named directory/file
identities are rechecked before permission changes and exposure. Only copied
files become0440/root:60999 and the copied child0710. A no-replace outer rename
publishes the generated UUID child; both source and destination parents must be
flushed. Cancellation or uncertainty after that rename remains publication
uncertainty and never rolls back a possibly visible copy.

Original permissions, inodes and link counts remain unchanged. No hardlinks,
overwriting or arbitrary privileged GUI paths are introduced. The console
separates the capture result from the copy result and prints the exact recovery
folder only for a verified published copy. The fixed export parent is now
listable by the dedicated controller group only (0750); copied children remain
traversal-only0710 and files0440. Trusted media provisioning must create the
parent with that exact mode; runtime does not chmod or adopt an older0710 parent.
Private originals remain unchanged.

The graphical restore controller lists at most16 entries from that fixed parent,
excluding hidden workspaces and noncanonical UUID names. It admits only held,
root-owned group60999 children and regular single-link copied files with exact
permissions, matching devices and bounded lengths; symlinks and changed root or
named identities refuse. A seventeenth entry refuses the list. Candidate labels
show a shortened image ID and payload length, explicitly not verified contents.
Selection still uses independent inspection/staging and descriptor handoff.
Refresh, empty/unavailable/failure outcomes and an advanced known-folder fallback
are localized; manual paths never become privileged opens. No system-wide image
search, arbitrary privileged browser or metadata parser is introduced.

Native UID60999 access, group isolation and actual GUI use still need measurement
on freshly provisioned0750 exports. Graphical capture selection is not delivered
by this console component.

The export parent is bounded to16 entries, including hidden workspaces. Empty
successful workspaces currently remain, so this component admits at most eight
successful exports before trusted ownership review/maintenance. Failed or
uncertain partials also consume the bound. No automatic deletion of originals,
partials or copies is authorized by the bridge. Provisioning must budget the
private image, recovery copy and restore staging separately, plus journal and
filesystem overhead.

The capture directory must be provisioned as part of a real media/storage
installation. A staged service template alone is not bootable recovery media.
Native installed capture/cancel/publication, usable image access, independent
boot/physical authorization and a full OS restore loop remain open before Linux
disk beta qualification. The desktop app remains supported on Windows, macOS
and Linux throughout the staged beta program.

## Verification checkpoint — 2026-11-06

Independent review caught and corrected a production catalog-provider mismatch
and separation of durable capture from presentation/host health.194 focused
warning-as-error Release cases pass, alongside nine producer tests and a
RecoveryHost Release build with zero warnings/errors. The first review test run
had six failures in an output-only console fake; the fixture was corrected
without relaxing production checks, and the failed run remains historical.
Localization covers2,008 keys in19 catalogs. Existing native ext4 transaction
rows do not execute kernel storage on macOS; no native test is inferred from
their ordinary passing test rows. No unrelated full suite was repeated here.

## Export verification checkpoint — 2026-11-06

The81 affected warning-as-error Release cases, ten producer tests and the host
Release build pass, with no warnings/errors. Independent review verified the
held-copy permissions, publication and asynchronous cleanup boundaries. The
first executed export run exposed sealed streams left at EOF before inspection;
positions were corrected before the passing checkpoint. Earlier failures remain
historical. Linux native fixture guards return without kernel execution on
macOS: those ordinary rows establish no ext4/mount/group-access evidence. The
qualified CI fixture and installed capture-to-wizard OS loop remain required.
