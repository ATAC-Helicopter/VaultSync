# VaultSync 1.8.11 — Reliability & Maintenance

**Status:** Draft candidate preparation; no merge or publication approved.
**Stable target:** 2026-12-14 (provisional; qualification controls release timing).
**Source:** `release/1.8.11` from Stable, preserving post-1.8.10 documentation and CI.
**Tracking:** VS-1898 / #906 / #907.
**Predecessor:** 1.8.10.

## Scope

- Apply the December .NET security servicing update. The runtime floor is 10.0.16 and the SDK baseline is 10.0.405 (VS-1997, #787).
- Dual-owner updater validation for the exact official repository identities; historical manifest compatibility without relaxing tag, size, SHA-256 or asset identity checks.
- BUG-19059 backport from #903, credited to @ameenalqershi; new regression tests on this branch require separate execution.
- BUG-19055 backport from 1.9.0 for automatic verification of stored folders and ZIPs against the backup’s own snapshot.
- Recover from an archive upload I/O error through the existing single-stream retry. Regression tests exercise a damaged partial archive and a persistent failure.
- Persistent, verified AppImage install and autostart backport from Beta 3 (#899).
- Reconcile Dependabot with #736: Avalonia 12.2.1 (including the 1.8.x Inter font), SkiaSharp 4.159.0 and HarfBuzzSharp 15.0.0.100 across all pinned native RIDs; Microsoft.Data.Sqlite, ProtectedData and System.Drawing.Common 11.0.0; Spectre.Console.Cli 0.57.2. Retain Dapper 2.1.100, coverlet 10.1.1, Test SDK 18.12.0, xUnit analyzers 2.4.0 and CodeQL 4.39.5; align setup-java 6.3.0, upload-artifact 7.0.2 and download-artifact 8.0.2. Runtime stays .NET 10; retain 1.8.x LiveCharts and app behavior. Refs #733, #855, #879, #880, #762, #894, #896, #897, #900 and #901. All newly aligned versions are candidates, not qualified releases.
- No whole-disk recovery, schema or backup-format changes.

## Qualification gates (all pending unless CI or manual evidence is linked)

- [ ] Hosted Windows, Linux and macOS warning-as-error builds and test suites; release metadata and script checks.
- [ ] Fresh NuGet restore and transitive advisory audit; verify existing SQLite databases, encrypted settings/ProtectedData, Windows notifications, CLI command compatibility, native rendering/font ABI, LiveCharts, Wayland/X11 and native packages. Repeat actual 1.8.10 upgrade qualification on the new dependency head; earlier evidence applies only to its recorded source.
- [ ] Verify 1.8.10 -> 1.8.11 against actual published predecessor; patch and installer fallback, Store packaging and platform-specific checks.
- [ ] Exercise legacy/current URL combinations, wrong owner, wrong asset/tag, corrupted manifest and bad digest. Reject metadata outside the official repository allowlist; GitHub-published digests and exact asset identity remain mandatory.
- [ ] AppImage install on persistent and temporary paths; restart and login after update; interrupted or rejected installation leaves previous verified bytes.
- [ ] Verify backup, restore, independent bytes and repeated changed-file snapshots on all platforms.
- [ ] 1.8.11 -> 1.9.0 with qualified final assets when available; simulated migration before transfer and real validation after authorized transfer.
- [ ] Separate owner approval, publish transition release while old URL is canonical, verify adoption and manual fallback. Never recreate the old repository path.
- [ ] After owner-approved transfer, verify redirects, release metadata generator, workflows/secrets, Discord, site, Project #7 and Store identity. Preserve original application identifiers and existing user data.
- [ ] Forward-port any unique 1.8.11 corrections to the 1.9 line without merging 1.9 work into the maintenance branch.

Legacy clients that miss the bridge may require manual update; a GitHub redirect does not bypass their strict URL allowlist. No changes to permissions or repository ownership are part of this PR.

## Migration sequencing

Publish the qualified bridge release under ATAC-Helicopter before transfer. The owner now plans to publish 1.9.0 Recovery Horizon under ATAC-Helicopter/VaultSync before transferring the repository to FGLabs-dev. Qualify 1.8.11 -> 1.9.0 with the final assets while the original owner remains canonical; also exercise direct 1.8.10 -> 1.9.0 installer fallback for users who skipped the bridge. Only transfer after the stable 1.9.0 release and sufficient bridge/1.9 adoption, after the new-owner infrastructure is prepared. Validate the live redirect and release metadata immediately after the authorized transfer. If these conditions are not satisfied, delay the transfer. Maintain a provisional 30–60 day transition window after bridge publication, adjusted using download evidence and support feedback; asset download counts are not a count of unique upgraded installations. No duration guarantees complete uptake. Retain the old URL redirect, keep an explicit manual download route at fglabs.dev, and never recreate the old repository path. The qualification script accepts exact asset URLs under both official owners, but the live post-transfer API and integrations require separate validation. Interactive AppImage, UAC/polkit and Store runtime testing remain distinct from hosted executable qualification.

## Hosted candidate qualification checkpoint — 2026-12-08

Exact source: `8e83f4bd9f0a2ee118cc87a79afbf7f583d908b1`.

- [CI](https://github.com/ATAC-Helicopter/VaultSync/actions/runs/47942343428): Windows, Linux and macOS warning-as-error builds; 988/988 Core tests on each host (2,964 executions, zero failures or skips); 166 script tests in [PR Quality Gates](https://github.com/ATAC-Helicopter/VaultSync/actions/runs/47942343071), including metadata and Store manifest preflight.
- [Updater qualification](https://github.com/ATAC-Helicopter/VaultSync/actions/runs/47942336321): all five native predecessor-to-candidate patch paths passed (Windows x64, Linux x64 and ARM64, macOS Intel and Apple Silicon); rejected corrupted archive and unlisted base without mutation; waited for the parent, verified every installed file, started the new app, preserved an external data sentinel. Windows unattended installer and both Debian package upgrades passed. Canonical manifest validated 18 assets; SBOM and provenance jobs passed.
- CodeQL, Sonar and Work Tracking passed on this source. The direct-download candidate artifacts are not final Stable artifacts. Store upload was intentionally disabled for this run; Store runtime, manual AppImage/login and interactive install checks are not claimed. A follow-up enables candidate-only Store packaging/provenance, still with draft assembly disabled. Final approval requires the new exact-source run and newly built Stable release assets.

## Final release procedure (not executed)

1. Complete outstanding platform checks or record explicit maintainer acceptance of any deferred manual qualification; never label unperformed checks as passing.
2. Obtain owner approval and promote the reviewed maintenance PR to Stable with a merge commit; do not merge Dev's 1.9 work into Stable.
3. Run Build Release Assets from Stable: channel stable, previous 1.8.10, target 1.8.11, release_candidate false, all three patch options enabled, Store upload enabled. Require all applicable checks and source-bound manifest/provenance to pass.
4. Create an unpublished draft targeting the verified Stable commit, then assemble from the successful Stable run using prepare_draft_from_run. Do not reuse release-branch binaries. Review assets and release notes before explicit publication and separate Store submission.
5. Keep the 1.9 release tracked independently in #736 / #673; update its stable predecessor and qualify before publication. Transfer only after 1.9.0 and transition adoption.
