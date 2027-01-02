# Releasing VaultSync (Windows, macOS, and Linux)

This document defines the current release packaging flow.

## Promotion and private remediation

Use merge commits preserving original work on every non-Stable integration
branch. Stable's **first-parent history** contains only qualified release or
hotfix promotion merge commits; the complete Git graph retains incoming
individual commits. Do not squash, rebase, fast-forward or push standalone
changes directly to Stable. Release promotion requires its independent checks.

Privately reported vulnerabilities belong in a draft private GitHub Security
Advisory, with confidential patches and reproduction held in its temporary
private fork until coordinated disclosure. Target the shipped stable lineage
rather than adding unreleased 1.9 features to a maintenance release. A small
regression pass alone cannot qualify a public update: native Windows, macOS,
Linux artifacts, updater/rollback and provenance/review gates remain required.
See [engineering workflow](ENGINEERING_WORKFLOW.md) and [security](../SECURITY.md).

## Release cadence

- Minor releases target seven days and have a fourteen-day maximum from the
  preceding Stable release.
- P0 safety or data-integrity work blocks the active minor. Unfinished
  non-blocking work moves to the next minor instead of extending the train.
- Minor releases do not require a beta. An unpublished stable candidate still
  runs the complete release matrix before promotion.
- Major releases begin after their planned minor train is complete and use one
  or more explicit betas when the combined feature set is stable enough for
  broader qualification.
- Recovery Horizon 1.9.0 follows its explicit release contract and gates; later
  family releases remain unscheduled until their predecessor is qualified.

## Prerequisites
- Serviced .NET 10 SDK from `global.json` (currently 10.0.405 on the 1.9 preparation branch), with embedded
  runtime verification against the [runtime security contract](RUNTIME_SECURITY.md)
- Inno Setup (Windows installer)
- Repo version/changelog already updated for the target release
- The current stable release is `1.8.10` (2026-11-15).
- Active development is `1.9.0` on `work/1.9-roadmap-realignment`, sole draft
  PR #736 into `Dev`. Read AGENTS.md, release/1.9-family.json and the owning
  release contract before changing an existing preparation PR.
- `release/1.9.0` is a protected release identity, not the assembled head.
  Promotion to `Stable` still requires the actual release gates and reviews.
- The owner-approved 1.8.9 maintainer exception is recorded on
  [PR #634](https://github.com/ATAC-Helicopter/VaultSync/pull/634#issuecomment-5694495168).
  It allowed missing review approval and documented interactive/Store-runtime
  gaps for promotion through #660; it did not claim those checks passed,
  weaken repository protections, waive failed automated checks, publish the
  draft, or authorize a Store submission. Follow-up gate #633 remains open.
- Do not create a beta or prerelease implicitly. A prerelease requires an
  explicit release decision, a version suffix, and the beta workflow inputs.

## Changelog protocol

Follow [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/) and
CONTRIBUTING.md. Keep one linked `Unreleased` section with the explicit active
target, standard ordered categories and at most 22 words per entry excluding
its work ID. Historical dates use `YYYY-MM-DD`; preserve IDs and shipped scope.
Run `python3 scripts/changelog.py check` before pushing.

At publication, freeze only the qualified target notes under
`## [<version>] - YYYY-MM-DD`, create a fresh `Unreleased` section for the next
authorized target, update comparison links and synchronize release metadata.
Extract reviewable notes with `python3 scripts/changelog.py notes --version <version>`.
Backfills update documentation only; never rewrite release tags, assets or
publication dates. Keep original detail in the linked evidence archive.

## 1) Windows Installer
1. Publish:
   ```bash
   dotnet publish src/VaultSync.UI/VaultSync.UI.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true
   ```
2. Build installer using `installer/VaultSyncInstaller.iss`.
3. Upload generated `VaultSyncInstaller.exe` to GitHub Release assets.

## 2) macOS DMG
1. Publish both architectures:
   ```bash
   dotnet publish src/VaultSync.UI/VaultSync.UI.csproj -c Release -f net10.0 -r osx-arm64 --self-contained true
   dotnet publish src/VaultSync.UI/VaultSync.UI.csproj -c Release -f net10.0 -r osx-x64 --self-contained true
   ```
2. Build `.app` and `.dmg` using repository scripts.
3. Upload both DMGs to release assets.

## 3) Linux Direct Assets
1. Publish both Linux architectures:
   ```bash
   dotnet publish src/VaultSync.UI/VaultSync.UI.csproj -c Release -f net10.0 -r linux-x64 --self-contained true
   dotnet publish src/VaultSync.UI/VaultSync.UI.csproj -c Release -f net10.0 -r linux-arm64 --self-contained true
   ```
2. Build Linux archives:
   ```bash
   bash scripts/build_linux_release.sh 1.8.10 x64 src/VaultSync.UI/bin/Release/net10.0/linux-x64/publish
   bash scripts/build_linux_release.sh 1.8.10 arm64 src/VaultSync.UI/bin/Release/net10.0/linux-arm64/publish
   ```
3. Upload the generated `.tar.gz`, `.deb`, and `linux-x64` `.AppImage` artifacts.
   The `.tar.gz` archives include `install.sh` and `uninstall.sh` for a
   per-user Linux install that works across distro families:
   ```bash
   tar -xzf VaultSync-<version>-linux-<arch>.tar.gz
   ./install.sh
   ```

## 4) Patch/Updater Assets
Create patch manifest and patch archives as described in `docs/UPDATER.md`.

Patch automation requires one primary qualified predecessor:
- set `previous_version` to the exact version validated against the patch
- platform-specific additional candidates come only from
  `activeRelease.patchBaseCandidates` in `release/release-metadata.json`
- do not use ranges or infer compatibility with older releases
- unlisted versions must use the full installer fallback

Stable example:
- branch: `Stable`
- release channel: `stable`
- `previous_version = 1.8.8`
- `target_version = 1.8.9`

Pre-merge release candidate example:
- branch: `release/1.8.9`
- release channel: `stable`
- `release_candidate = true`
- `previous_version = 1.8.8`
- `target_version = 1.8.9`
- candidate artifacts remain GitHub Actions qualification artifacts only.
  Final release and draft assets must be freshly generated from `Stable` after
  the release PR merges into `Dev` without squashing and the `Dev` promotion
  merges into `Stable` with a merge commit. Do not reuse candidate binaries.

This mode builds the exact stable-version binaries from the release branch
without merging the release PR. The workflow rejects a candidate build unless
the branch name exactly matches `release/<target_version>`.

Optional prerelease example (only after an explicit release decision):
- branch: `Dev` after the beta changes are merged there
- release channel: `beta`
- `release_candidate = false`
- `previous_version = 1.8.10` for the first 1.9.0 beta, after exact predecessor
  qualification
- `target_version = <approved-1.9.0-beta-suffix>`; the exact value must also
  match `activeRelease.version` and the UI project version on `Dev`
- `include_linux_patches = false` when the previous Linux build can be installed under `/opt/vaultsync`, so Linux users receive installer fallback instead of an unwritable patch apply.
- Omit patch assets for package-managed Windows, macOS, or Linux releases unless the exact package/install layout has been update-tested on that OS.

See the [staged beta program](BETA_PROGRAM_1.9.0.md) before changing canonical
versions or dispatching assets. The beta package and informational versions
carry the prerelease suffix. The release line, CLI assembly and file versions,
and Store package version use the numeric version.

The `release_candidate` switch is not used for beta builds. It exists only to
build unpublished, stable-version candidate assets from a matching release
branch before the final merge into `Stable`.

### Executable candidate qualification and draft staging

For each enabled platform patch option, the asset workflow exercises the
released predecessor helper on the corresponding native runners. Coverage
includes Windows x64, Linux x64/ARM64, and macOS Apple Silicon/Intel.
It verifies rejection of corrupt archives and unlisted bases without mutation,
waiting for parent-process exit, every installed file hash, preservation of an
external user-data sentinel, and startup of the updated app. Windows and Debian
installer upgrades also run on disposable runners. Interactive UAC/polkit,
Wayland/Xorg and packaged Store behavior remain separate qualification
requirements.

After a full `Stable` asset run succeeds, an explicitly requested existing draft can be
staged without rebuilding by dispatching the same workflow with
`prepare_draft_from_run=<successful run ID>` and the matching candidate/version
inputs, with `release_candidate=false` and dispatch from `Stable`. This mode
rejects release-branch source runs, commits outside Stable ancestry, changed
application/package sources, a failed source
run, a mismatched manifest commit, missing or extra files, or a published release.
Before dispatch, a maintainer must set the unpublished draft's target to the
qualified build commit; the job checks it and does not elevate `GITHUB_TOKEN`
permissions to retarget workflow-changing commits.
It validates the complete platform/patch/Store matrix, retains the original build
commit, and resumes only byte-identical draft uploads without overwriting them.
SBOMs, attestations, and qualification evidence remain linked Actions artifacts;
do not attach unexpected files outside the canonical release-manifest contract.

Patch builds require one primary qualified predecessor through
`previous_version`. This produces a manifest with:
- `previousVersion` for backward compatibility
- `baseVersions` containing that predecessor plus only the platform-specific
  candidates whose published managed-file inventory is a subset of the target
  payload

The workflow downloads each candidate's published platform patch manifest and
performs the subset check while building the new payload. If the target removed
even one candidate-managed file, that base is omitted and uses the installer.
Do not edit the generated allowlist or use version ranges. Older and unlisted
installs must fall back to the full installer.

Patch assets are only safe for installs whose application directory can be
updated in place by the running user, or for an OS-specific elevated patch path
that has been re-qualified for that release. Package-owned installs such as
Windows Program Files, macOS `.app` bundles, and Linux `/opt/vaultsync` installs
must use the full installer fallback unless the release notes and tests
explicitly say otherwise.

### Future Patch Compatibility Maintenance

For every new release, update `release/release-metadata.json` before building
assets:

```json
"previousVersion": "<latest stable>",
"compatiblePredecessors": [
  "<latest stable>"
],
"patchBaseCandidates": {
  "windows": [],
  "macos": [],
  "linux": []
}
```

Use `previousVersion` for the one primary predecessor that every direct-download
platform must support. Add older direct-patch candidates only when a platform has
an intentional compatibility path:

```json
"patchBaseCandidates": {
  "windows": ["<older windows-safe version>"],
  "macos": ["<older macos-safe version>"],
  "linux": ["<older linux-safe version>"]
}
```

The release-assets workflow applies the same candidate mechanism to Windows,
macOS, and Linux. It automatically downloads each candidate's published platform
patch manifest, rejects mismatched or duplicate inventories, and omits any base
whose managed files are not all present in the target payload. Omitted,
unknown, or unlisted versions use the full installer fallback.

Do not add broad ranges such as `>=1.8.7`. Exact versions are the safety
contract. Be especially conservative on macOS when a previous release used a
different bundle layout; list only bases whose patch root matches the current
`VaultSync.app` contract or has an explicit bridge path.

After all platform jobs complete, the workflow downloads the artifacts they
actually produced and generates `vaultsync-release-manifest.json`. Its v1 schema
is [`docs/schemas/release-manifest-v1.schema.json`](schemas/release-manifest-v1.schema.json).
The manifest records the release identity, qualified predecessor, source
commit, and each direct-download asset's platform, architecture, package kind,
exact byte size, SHA-256 digest, and official GitHub download URL. The generator
fails on missing, duplicate, unexpected, empty, or altered assets; the manifest
is deliberately excluded from its own digest set.

To validate a downloaded manifest and its colocated assets offline:

```bash
python3 scripts/release_manifest.py validate \
  --manifest release-assets/vaultsync-release-manifest.json \
  --asset-root release-assets
```

Manifest validation reads files inside the current directory by default. For
artifacts staged elsewhere, use `--workspace` with the trusted staging directory.

While supporting clients through 1.8.11, verify that the published release's
public API target reads `Stable`. If GitHub still reports the draft's commit
SHA after publication, check that the tag resolves to the qualified source,
update the release metadata to `Stable`, and verify that the tag and asset
digests stayed the same. Run an update check in the released predecessor
against the public feed, alongside the packaged patch qualification.

The post-publish readiness gate downloads the manifest and compares it with
GitHub's live asset metadata. Any missing or unexpected name, byte-size change,
digest change, unsafe URL, or schema mismatch blocks the release.

### Offline checksum verification

Download `vaultsync-release-manifest.json` and the package to verify into the
same directory. This macOS command reads the expected SHA-256 and checks the
local bytes without trusting the package filename supplied by a different
source (`sha256sum -c -` is the equivalent final command on Linux):

```bash
asset="VaultSync-1.8.9-linux-x64.tar.gz"
expected="$(jq -er --arg name "$asset" '.assets[] | select(.name == $name) | .sha256' vaultsync-release-manifest.json)"
printf '%s  %s\n' "$expected" "$asset" | shasum -a 256 -c -
```

On Windows PowerShell:

```powershell
$asset = "VaultSync-Setup-1.8.9.exe"
$manifest = Get-Content .\vaultsync-release-manifest.json -Raw | ConvertFrom-Json
$expected = ($manifest.assets | Where-Object name -eq $asset).sha256
$actual = (Get-FileHash ".\$asset" -Algorithm SHA256).Hash.ToLowerInvariant()
if (-not $expected -or $actual -cne $expected) { throw "SHA-256 verification failed for $asset" }
```

Before using a checksum, confirm the manifest itself came from the matching tag
on the official `ATAC-Helicopter/VaultSync` GitHub Releases page.

### SBOM and provenance verification

The `release-supply-chain-proof` workflow artifact contains one SPDX 2.3 JSON
document per self-contained direct package, an exact artifact-to-SBOM index,
and the package checksum list. Validate the complete set against the canonical
manifest without network access:

```bash
python3 scripts/release_sbom.py validate \
  --manifest release-assets/vaultsync-release-manifest.json \
  --sbom-root release-supply-chain-proof/sboms
```

GitHub attestations bind the final installer, DMG, tarball, Debian package, or
AppImage bytes—not an intermediate publish directory—to this repository,
workflow run, triggering event, and commit. The shared release rule additionally
attests the canonical manifest and every patch JSON/ZIP, retains offline proof,
and verifies all subjects against the exact signer/ref/commit before draft upload.
See [release signing policy](RELEASE_SIGNING.md). Verify a downloaded package online:

```bash
gh attestation verify VaultSync-Setup-1.8.9.exe \
  --repo ATAC-Helicopter/VaultSync \
  --signer-workflow ATAC-Helicopter/VaultSync/.github/workflows/release-assets.yml \
  --source-ref refs/heads/Stable \
  --source-digest ce0f7dbd1c674814c9454c110767986d5cc3414c \
  --deny-self-hosted-runners
```

For later offline verification, prepare the bundle and current public trusted
roots while connected:

```bash
gh attestation download VaultSync-Setup-1.8.9.exe \
  --repo ATAC-Helicopter/VaultSync
gh attestation trusted-root > trusted_root.jsonl
```

Move the package, downloaded `sha256:*.jsonl` bundle, trusted root, and GitHub
CLI to the offline machine, then run:

```bash
gh attestation verify VaultSync-Setup-1.8.9.exe \
  --repo ATAC-Helicopter/VaultSync \
  --signer-workflow ATAC-Helicopter/VaultSync/.github/workflows/release-assets.yml \
  --source-ref refs/heads/Stable \
  --source-digest ce0f7dbd1c674814c9454c110767986d5cc3414c \
  --deny-self-hosted-runners \
  --bundle 'sha256:DIGEST.jsonl' \
  --custom-trusted-root trusted_root.jsonl
```

Refresh trusted roots before each archival transfer when possible; an offline
copy cannot reveal trust-root revocations that occurred after it was captured.

## 5) Release Checklist
- Run the release gate before publishing:
  ```powershell
  powershell -ExecutionPolicy Bypass -File scripts/release_readiness_gate.ps1 -TargetVersion 1.8.9 -ReleaseTrack 1.8.x -TargetMilestone 1.8.9
  ```
- Run the release gate again after GitHub Actions uploads assets:
  ```powershell
  powershell -ExecutionPolicy Bypass -File scripts/release_readiness_gate.ps1 -TargetVersion 1.8.9 -ReleaseTrack 1.8.x -TargetMilestone 1.8.9 -Phase PostPublish
  ```
- `CHANGELOG.md` updated
- `docs/WHATS_NEW.md` updated
- relevant wiki/help docs updated
- build/test validation captured
- release assets uploaded (installer/DMG/Linux archives/patch assets)
- canonical release manifest generated from the final direct-download assets
  and validated against the same bytes before upload
- one validated SPDX 2.3 SBOM per self-contained package, with final-byte
  provenance and SBOM attestations plus mandatory full-inventory online/offline verification
- every direct-download asset exposes a GitHub SHA-256 digest and the updater
  rejects missing, mismatched, or non-official integrity metadata
- Windows SmartScreen and macOS Gatekeeper instructions remain current

## 6) Unsigned Distribution Policy
VaultSync direct-download builds are intentionally unsigned because paid
platform signing programs are outside the supported release budget. Native publisher signing
and notarization are not release gates. Provenance signatures are mandatory
under [the release signing policy](RELEASE_SIGNING.md). Integrity verification and clear user
disclosure are mandatory compensating controls:

- publish only through the official `ATAC-Helicopter/VaultSync` release page;
- keep GitHub-provided SHA-256 asset digests available;
- verify installer, manifest, and patch digests and exact sizes before use;
- fail closed to the official release page when verification is unavailable;
- document the expected SmartScreen and Gatekeeper prompts.

Never describe an unsigned package as signed, notarized, or publisher-verified.

macOS users may need to run:
```bash
xattr -dr com.apple.quarantine /Applications/VaultSync.app
```

Linux AppImage users may need to run:
```bash
chmod +x VaultSync-<version>-linux-x64.AppImage
./VaultSync-<version>-linux-x64.AppImage
```

Linux tarball users can install VaultSync into their user app menu without root:
```bash
tar -xzf VaultSync-<version>-linux-<arch>.tar.gz
./install.sh
```

Linux `.deb` users on Debian/Ubuntu/Zorin can install through the graphical package installer, or with:
```bash
sudo apt install ./VaultSync-<version>-linux-<arch>.deb
```

## Related Docs
- `docs/UPDATER.md`
- `docs/WHATS_NEW.md`
- `CHANGELOG.md`
- `ROADMAP.md`
