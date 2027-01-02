# Patch-Based Updater

VaultSync uses GitHub Releases for update discovery and supports patch assets to avoid full-installer downloads on every update.

The primary patch base for 1.9.0-beta.3 is the published 1.9.0-beta.2.
Each platform and package layout requires its own installed upgrade and
user-data-preservation check. Other installations use the full package.

The 1.9 staging change accepts exact release assets under the current
repository owner and the planned FG Labs owner. This is preparation for a
possible transfer, not permission to transfer today: a compatible release must
ship and be adopted first. See [organization transfer](ORGANIZATION_TRANSFER.md).

## Channels
- Stable: latest non-prerelease release.
- Beta/Dev: when enabled in settings, discovers published releases whose
  `target_commitish` is `Dev`, compares their version tags with the installed
  version and the stable candidate, and requires a valid canonical manifest.
  This field selects a channel; the updater downloads release assets, not branch
  contents. A new source commit with the same version is not a new update.

The 1.9.0 beta packaging source may be the unmerged preparation head. Its actual
SHA/ref must remain bound to provenance, and its immutable tag must select that
SHA. Keeping `target_commitish=Dev` for old-client discovery does not merge #736
or change Dev. Draft assembly now checks this binding and the exact complete
non-Store beta inventory before/after upload. It creates no tag or release and
never publishes. Live staging and exact installed 1.8.9 upgrades are not yet
qualified; see [release signing](RELEASE_SIGNING.md#unmerged-190-beta-source--vs-1902).

## Required Release Assets
- Canonical release manifest:
  - `vaultsync-release-manifest.json`
- Patch manifest:
  - `vaultsync-patch-<platform>.json`
- Patch archive:
  - `vaultsync-patch-<platform>.zip`
- Windows installer:
  - `VaultSyncInstaller.exe`
- macOS bundles:
  - architecture-specific DMGs, each containing the canonical `VaultSync.app`
- Linux bundles:
  - `VaultSync-<version>-linux-x64.deb`
  - `VaultSync-<version>-linux-arm64.deb`
  - `VaultSync-<version>-linux-x64.AppImage`
  - `VaultSync-<version>-linux-x64.tar.gz`
  - `VaultSync-<version>-linux-arm64.tar.gz`

The Linux `.tar.gz` bundles include `install.sh` and `uninstall.sh` for a
per-user install that creates a desktop launcher, icon, and `vaultsync`
command under `~/.local` without requiring a distro-specific package manager.

macOS can use architecture-specific patch names:
- `vaultsync-patch-macos-apple-silicon.*`
- `vaultsync-patch-macos-intel.*`

For the planned **VaultSync 1.8.11** maintenance release, **1.8.10** is the only
configured direct-download patch predecessor. All patch and installer assets
require qualification on the actual installed predecessor. Other versions use
verified full-installer fallback when the patch is not eligible.

### Planned repository transfer

1.8.11 explicitly accepts exact release asset paths from
`ATAC-Helicopter/VaultSync` and `FGLabs-dev/VaultSync`. A historical manifest
can use the former while GitHub's published metadata uses the latter; size,
digest, exact tag, filename and release identity checks still apply. The old
GitHub REST endpoint relies on GitHub's repository transfer redirect. Do not
reuse the old repository path or transfer ownership before the compatibility
release is qualified and published at the old location.

An installed 1.8.10 or earlier client that misses the transition release may
reject new-owner URLs after the transfer. Keep the official manual installer
available and explicitly document this limitation. Do not weaken existing
verification or promise automatic recovery on unmodified legacy clients.
AppImage users currently running a temporary image may need a full persistent
AppImage download for the initial upgrade.

VaultSync 1.8.9 targets 1.8.8 as its primary patch predecessor on every direct-
download platform. Windows, macOS, and Linux additionally consider 1.8.2,
1.8.3, 1.8.5, 1.8.6, and 1.8.7, but include each base only when its published
managed-file inventory is overlay-safe for the final target payload. Version
1.8.4 is incompatible, and every omitted or unlisted base uses the full
installer fallback. The exact 1.8.8 upgrade path still requires 1.8.9
release qualification; platform patch assets remain opt-in.

All 1.8.8 macOS installations already use the canonical `VaultSync.app`
layout, so the 1.8.9 patch can update and verify the complete application
bundle relative to that root when macOS patch assets are explicitly enabled.
Earlier macOS versions are only included when their published patch inventories
remain overlay-safe or have an explicit bridge path.

VaultSync 1.8.7 includes one architecture-aware bridge patch for the exact
1.8.6 predecessor. The 1.8.6 helper updates its legacy `Contents/MacOS`
payload; on restart, 1.8.7 copies that complete bundle into a staged canonical
`VaultSync.app`, writes and verifies the canonical `Info.plist`, applies the
stable ad-hoc identity, launches the canonical app, and then moves the legacy
architecture-named bundle to Trash. If migration cannot be completed, the
legacy bundle is retained and the full DMG remains the recovery path. Later
macOS patches update and verify the complete `.app` bundle relative to its root.

Linux can use architecture-specific patch names:
- `vaultsync-patch-linux-x64.*`
- `vaultsync-patch-linux-arm64.*`

## Runtime Expectations
- Updater checks according to Settings policy.
- A newer release is offered only after its canonical manifest is downloaded
  from the official GitHub release, matched to the exact release tag and
  channel, and reconciled with GitHub's complete asset list.
- Asset selection uses the manifest's official URL, exact byte size, and
  SHA-256. A missing manifest, unsupported schema, duplicate or unexpected
  asset, unsafe URL, or metadata mismatch fails closed instead of presenting an
  unverified download.
- Canonical and platform patch manifests are immutable for a published release
  and are cached on disk by official URL, exact size, and GitHub-published
  SHA-256. Cache bytes are rehashed before every use; linked, truncated,
  oversized, or tampered entries are ignored and never trusted as release
  metadata. This keeps scheduled checks and restarts from repeatedly increasing
  GitHub asset download counters for the same release.
- Patch apply does not replace user config/data.
- A failed in-process replacement restores overwritten files and removes newly created files before reporting failure.
- Full power-loss atomicity requires a future directory-level installer transaction; until then, release qualification must exercise interrupted updates and retain full-installer recovery.
- Installer fallback is used when patch update is not viable.

## Patch Manifest Base-Version Rules
- Legacy manifests may declare one exact base version via `previousVersion`.
- Current release automation always emits the primary qualified predecessor and
  may add platform-specific older bases proven overlay-safe from their published
  patch-manifest file inventories.
- `baseVersions` is an exact allowlist, not a version range.
- Patch preflight and helper apply both require the installed version to match one listed base exactly.
- If the installed version is not listed, VaultSync must fall back to the installer.
- Prerelease labels are part of the exact version identity, so `1.7.4-Beta.1` and `1.7.4` are treated as different bases.

Patch archives do not remove obsolete files. An additional base is therefore
eligible only when every file managed by its published patch manifest also
exists in the target payload. The release build checks that condition per
platform, requires the reference manifest target to match the exact candidate,
rejects duplicate managed paths, and omits incompatible candidates
automatically. Omitted, unknown, or unlisted versions use the full installer.
Maintainers should update `previousVersion`, `compatiblePredecessors`, and the
per-platform `patchBaseCandidates` in `release/release-metadata.json` for each
new release; see `docs/RELEASING.md` for the future-release maintenance recipe.

Patch eligibility also depends on the install layout, not only the version.
Package-owned installs should use installer fallback unless the elevated patch
handoff has been re-qualified on that OS. macOS DMG update media is manual, so
opening a DMG must not close the running app as though installation completed.
Linux `.deb` installer fallback waits for `pkexec apt-get install` to finish;
when it succeeds, VaultSync starts a detached relaunch helper that waits for the
old process to exit before opening the installed `/opt/vaultsync/VaultSync.UI`
binary or `vaultsync` launcher. Linux AppImage updates use the same deferred
relaunch pattern because launching the downloaded AppImage while the old app is
still alive can be consumed by the single-instance guard.

Linux offers media for the running architecture. An AppImage installation
prefers an AppImage update. A Debian package requires `dpkg`, `apt-get` and
`pkexec`. When those tools are unavailable, VaultSync offers the AppImage or
tar archive for the same architecture, if present.

## Release Validation
After publishing assets, verify:
- canonical release manifest resolves and passes schema v1 validation
- every GitHub asset name, URL, size, and digest matches that manifest exactly
- patch downloads succeed
- patch apply succeeds on target platform
- installer fallback remains functional
- every base listed in `baseVersions` was validated against that same patch
  payload; additional bases have no managed files absent from the target

The updater and `scripts/release_readiness_gate.ps1 -Phase PostPublish` enforce
the same canonical release-manifest contract. Patch manifests remain a separate
payload-level contract describing the files inside one platform patch.

## Related Docs
- `docs/RELEASING.md`
- `docs/wiki/Updates.md`
- `CHANGELOG.md`

## 1.9.0 planning baseline

The stable `1.9.0` release contract requires upgrade and rollback from the
published `1.8.11`. The packaging workflow requires this baseline and qualifies
the full Windows installer, the macOS DMGs on Apple Silicon and Intel, and
the Debian packages on x64 and ARM64. These checks run even when patch assets
are disabled. The same run binds each installer to the canonical manifest and
retains test evidence with the source commit.

The 1.9.0 patch builder also checks the primary predecessor's published managed
file inventory. A macOS Apple Silicon rehearsal against 1.8.11 found four
obsolete managed assemblies, including the previous chart library. Use the
full DMG on that path. An overlay patch would leave those assemblies behind.

Patch delivery, interactive installation, other Linux package formats and
Store delivery require their own evidence before claiming support for those paths.

## Release provenance verification

Candidate, beta and stable release preparation verifies GitHub/Sigstore provenance
signatures for the canonical manifest and every declared asset, including patch
JSON and ZIP. Proof is retained outside the release asset inventory. Updater
schema, asset names and byte-integrity checks remain compatible; desktop clients
do not verify Sigstore at runtime. Native publisher signing and notarization
remain separate from provenance, and unsigned distribution metadata stays
truthful. See [release signing policy](RELEASE_SIGNING.md).
