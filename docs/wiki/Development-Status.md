# Development status — Recovery Horizon

Current stable is **1.8.11**, published December 10, 2026. The latest public
preview is [1.9.0 Beta 3](https://github.com/ATAC-Helicopter/VaultSync/releases/tag/v1.9.0-beta.3).
The 1.9.0 stable review is [#736](https://github.com/ATAC-Helicopter/VaultSync/pull/736)
and the combined candidate is in [#941](https://github.com/ATAC-Helicopter/VaultSync/pull/941).

## Current release and preserved work

The following **1.9.0 development** views were rendered from source `c7f76c86`
on November 16, 2026, with synthetic demonstration projects. They show desktop
preparation screens, not qualified boot media or a released system-recovery workflow.

![1.9.0 development Dashboard with history navigation and Disk cloning entry](https://raw.githubusercontent.com/ATAC-Helicopter/VaultSync/work/1.9-roadmap-realignment/docs/images/development/Dashboard.png)

![1.9.0 development recovery overview with explicit evidence and coverage limits](https://raw.githubusercontent.com/ATAC-Helicopter/VaultSync/work/1.9-roadmap-realignment/docs/images/development/Recovery.png)

1.9.0 owns disk capture and validation, bootable media, disk restore and
post-restore evidence. The beta program measured virtual Linux ext4 and Windows
NTFS profiles with GPT/UEFI and 512-byte logical sectors. Final media and native
package qualification are still open. Visit [Recovery](Recovery.md) for the
tested environments and macOS limits.

The implemented resource CLI has moved to **release/1.9.5**. Help, legacy
handbook and completion belong to **release/1.9.1**, adapted to the command tree
present there. Later release branches are scaffolds and do not establish product
readiness. Independent project-removal and text watcher safety fixes remain in
the 1.9.0 work. All prior work is retained in archive/1.9-before-roadmap-20261003.

See [complete release plan](Release-Plan.md),
[CLI development](CLI-Development.md),
[family contract](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/RELEASE_FAMILY_1.9.md),
and [Project #7](https://github.com/users/ATAC-Helicopter/projects/7).
Protected release integration remains PR-based; branch creation does not mean
that integration, native qualification or publication has completed.

## Recovery confidence scope — 2026-11-11

Measured image bytes, independently observed target restore/read-back, actual
cold boot, optional application checks and failure-domain assessments are
different proofs. Application correctness cannot be inferred from matching
hashes or even a booted OS. The
[1.9 evidence/semantic scope contract](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/RECOVERY_EVIDENCE_SCOPE_1.9.md)
documents explicit unsupported/stale/not-run outcomes and the future opt-in
test options without adding a beta requirement or claiming a release.

## Remaining gates

Qualify the final recovery medium through Capture → Validate → Boot → Restore → Validate
for each advertised profile. Verify final Windows, macOS and Linux packages,
upgrades from 1.8.11, rollback, signatures and provenance on the selected source.
Portable, offsite, unified recovery, assurance and BSC follow in their own
releases. BSC gates cannot block earlier releases. No new individual patch dates
were invented; the existing family horizon remains planning context.

## Consolidated release PRs and qualification

The current consolidated draft PRs are: 1.9.0 #736, 1.9.1 #746,
1.9.2 #752, 1.9.3 #753, 1.9.4 #754, 1.9.5 #747, 1.9.6 #755,
1.9.7 #756 and 1.9.8 #757. Duplicate preparation/fix PRs are closed as
superseded; source branches and commits are preserved. All release PRs remain
draft and none is enabled for automatic merge.

Dependabot #661 (test SDK) and #720 (CodeQL) were reviewed and merged into Dev.
BUG-19010/#749 fixes incomplete rendering-family updates; BUG-19011/#750 ports
CLI overrides with the Spectre API upgrade. Those fixes are assembled in 1.9.0
and propagated to the implemented 1.9.1/1.9.5 CLI variants. Unused Inter font
packaging is removed; remaining library consumers and replacement candidates
are documented in the dependency inventory.

Historical local suite measurements from October 2026 (not current release qualification): 1.9.0 937 .NET/107 Python; 1.9.1 942/116;
1.9.5 1056/116, warning-free full solution builds. BUG-19008 fixes captured console
disposal; BUG-19009 schedules mandatory workflows for embedded docs changes.
Current-head remote CI must be rechecked after release regrouping. Sonar previously
failed before analysis while looking up new PR keys; it is not claimed green.

[Complete daily work ledger](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/release-evidence/1.9-work-2026-10-03.md)
and [dependency audit](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/release-evidence/1.9-dependencies-2026-10-03.md)
record actual work, preserved history and remaining release gates.

## Active 1.9.0 workspace

The main working copy stays on `work/1.9-roadmap-realignment`, source of sole
[1.9.0 PR #736](https://github.com/ATAC-Helicopter/VaultSync/pull/736) into Stable.
Beta promotions use Dev.
All work intended to ship with 1.9.0 is added there. AGENTS.md, CONTRIBUTING.md
and the release contract record this context. The protected release/1.9.0 ref
retains older history and must not be mistaken for the assembled working tree.
Later-release implementation stays in its owning preparation branch and PR.
