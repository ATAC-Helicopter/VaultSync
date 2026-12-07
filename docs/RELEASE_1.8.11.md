# VaultSync 1.8.11 — Reliability & Maintenance

**Status:** Draft candidate preparation; no merge or publication approved.
**Stable target:** 2026-12-14 (provisional; qualification controls release timing).
**Source:** `release/1.8.11` from Stable, preserving post-1.8.10 documentation and CI.
**Tracking:** VS-1898 / #906 / #907.
**Predecessor:** 1.8.10.

## Scope

- Dual-owner updater validation for the exact official repository identities; historical manifest compatibility without relaxing tag, size, SHA-256 or asset identity checks.
- BUG-19059 backport from #903, credited to @ameenalqershi; new regression tests on this branch require separate execution.
- Persistent, verified AppImage install and autostart backport from Beta 3 (#899).
- Dapper 2.1.100, coverlet 10.1.1, Test SDK 18.12.0, xUnit analyzers 2.4.0, CodeQL 4.39.5. Retain the .NET 10 runtime and existing rendering stack pending further qualification.
- No whole-disk recovery, schema or backup-format changes.

## Qualification gates (all pending unless CI or manual evidence is linked)

- [ ] Hosted Windows, Linux and macOS warning-as-error builds and test suites; release metadata and script checks.
- [ ] Verify 1.8.10 -> 1.8.11 against actual published predecessor; patch and installer fallback, Store packaging and platform-specific checks.
- [ ] Exercise legacy/current URL combinations, wrong owner, wrong asset/tag, corrupted manifest and bad digest. Do not accept unsigned third-party metadata.
- [ ] AppImage install on persistent and temporary paths; restart and login after update; interrupted or rejected installation leaves previous verified bytes.
- [ ] Verify backup, restore, independent bytes and repeated changed-file snapshots on all platforms.
- [ ] 1.8.11 -> 1.9.0 with qualified final assets when available; simulated migration before transfer and real validation after authorized transfer.
- [ ] Separate owner approval, publish transition release while old URL is canonical, verify adoption and manual fallback. Never recreate the old repository path.
- [ ] After owner-approved transfer, verify redirects, release metadata generator, workflows/secrets, Discord, site, Project #7 and Store identity. Preserve original application identifiers and existing user data.
- [ ] Forward-port any unique 1.8.11 corrections to the 1.9 line without merging 1.9 work into the maintenance branch.

Legacy clients that miss the bridge may require manual update; a GitHub redirect does not bypass their strict URL allowlist. No changes to permissions or repository ownership are part of this PR.

## Migration sequencing

Publish the qualified bridge release under ATAC-Helicopter before transfer. The owner plans to transfer the repository before publishing 1.9.0 Recovery Horizon, so the major feature release launches from FGLabs-dev/VaultSync. Complete the bridge adoption window, verify the migration and new-owner release infrastructure, and qualify the 1.8.11 -> 1.9.0 update path before publishing 1.9.0. If those gates are not satisfied, delay the transfer or the 1.9.0 publication rather than bypassing them. Maintain a provisional 30–60 day transition window after bridge publication, adjusted using download evidence and support feedback; asset download counts are not a count of unique upgraded installations. No duration guarantees complete uptake. Retain the old URL redirect, keep an explicit manual download route at fglabs.dev, and never recreate the old repository path. The qualification script accepts exact asset URLs under both official owners, but the live post-transfer API and integrations require separate validation. Interactive AppImage, UAC/polkit and Store runtime testing remain distinct from hosted executable qualification.
