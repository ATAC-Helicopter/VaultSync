# VaultSync Roadmap

This is the canonical product and delivery roadmap for VaultSync.

It records what shipped, defines the active release, reserves identifiers for
planned work, and establishes the boundary between the Chronicle (`1.8`) and
Recovery Horizon (`1.9`) release families.

> **1.8 proves and explains recovery.**
>
> **1.9 expands what VaultSync can recover.**

## How to read this roadmap

- `Released` sections are historical records derived from tags, commits,
  `CHANGELOG.md`, and their linked GitHub issues.
- `Active` is approved implementation scope.
- `Planned` is sequenced but may be refined before its release branch opens.
- `Candidate` is directional and must not be presented as committed delivery.
- `P0` means release-blocking reliability, security, or usability work.
- `P1` means primary release value.
- `P2` means valuable work that may move without invalidating the release.

## Work-item protocol

- Product and engineering work uses `VS-xxxx`.
- Defects use `BUG-xxxxx`.
- Release gates may use `REL-xxxxx`.
- Each execution item has exactly one owning identifier. A bug-labelled item
  must never carry a `VS-xxxx` identifier, including legacy dual-ID titles.
- The first two digits of a `VS` identifier map to the release family:
  `18xx` for `1.8` and `19xx` for `1.9`.
- The remaining digits are allocated sequentially and are never reused.
- A work item spanning releases must be split into release-specific IDs.
- Changelog entries use the owning work ID; internal test-only or documentation
  notes may omit an ID when they do not represent separate user-facing scope.
- Issue, pull-request, project, changelog, and roadmap IDs must agree.

### Canonical execution-ticket format

```text
- [ ] `VS-xxxx` `P1` Clear one-line scope.
  - Scope: ...
  - Acceptance: ...
```

The checkbox is the delivery state. GitHub Project status, milestone, labels,
assignee, and dates mirror this file rather than defining a second roadmap.
Every project item requires Start and Target dates; Done items also require
Completed on. Missing Start dates trace to issue or pull-request creation.
Missing Target dates trace, in order, to the item's milestone due date, the
published date of its historical release, the matching release-horizon
milestone, or the close/merge date of completed unscheduled work. The sync
fails closed when none of those sources provides a defensible date.

Before synchronizing descriptions, run
`pwsh scripts/sync_project_descriptions.ps1 -ProjectNumber 7 -DryRun` and review
the structured change report. The synchronizer reconstructs wrapped roadmap
titles for matching, preserves manually maintained issue contracts, writes
only bodies carrying its `Synced from ROADMAP.md` ownership marker, and audits
the required project dates. A non-dry run repairs traceable missing dates and
refuses partial updates when any date lacks a canonical source.

## Product arc

| Family | Name | Product question |
|---|---|---|
| `1.7` | Sentinel | Can I trust the stored data? |
| `1.8` | Chronicle | What was protected, what changed, and what can be recovered? |
| `1.9` | Recovery Horizon | Can I recover from a disk or machine-level failure? |
| `2.0` candidate | Resilience | What failures can my protection strategy survive? |

---

# VaultSync 1.8 — Chronicle

## Family promise

> Understand what was protected, inspect how it changed, and see the evidence
> that supports recovery.

Chronicle remains focused on file/project protection, history, inspection,
verification evidence, understandable recovery decisions, usability, trust,
and stabilization. It does not add disk cloning or a new backup category.

## Released history

### 1.8.0 — History and Recovery Foundation

**Released:** 2026-06-20
**Tag:** `v1.8.0`
**Stable integration:** `874358e` / PR #365

Delivered:

- `VS-1802` history and recovery metadata foundation;
- `VS-1803` first-class History and Recovery navigation;
- `VS-1804` project timeline and event inspector;
- `VS-1805` labels, notes, tags, protected points, and known-good markers;
- `VS-1806` Dashboard recovery awareness and workflow links;
- `VS-1807` Recovery readiness, coverage, and prioritization;
- `VS-1812` roadmap, metadata, and localization alignment;
- `VS-1813` clear Backups/History responsibilities;
- `VS-1814`–`VS-1818` analysis, release-security, and maintainability work;
- `VS-1819` History shaping and analyzer cleanup;
- `VS-1820` release-readiness hardening;
- `BUG-18045`, `BUG-18047`–`BUG-18055` reliability, updater, path,
  responsiveness, cancellation, and dependency corrections.

### 1.8.1 — Recovery Assessment

**Released:** 2026-06-25
**Tag:** `v1.8.1`
**Release metadata:** `7d0cf0a`

Delivered:

- `VS-1824` portable Recovery assessment export;
- `VS-1825` encrypted staging and credential integration hardening;
- `VS-1826` Recovery search and focused triage;
- `VS-1827` milestone-scoped release gates;
- `BUG-18056` Linux updater and shared metadata fixes;
- `BUG-18057` Linux single-instance enforcement.

### 1.8.2 — Snapshot Explorer

**Released:** 2026-07-04
**Tag:** `v1.8.2`
**Release metadata:** `18f2eee`

Delivered:

- `VS-1808` asynchronous Snapshot Explorer browsing, preview, search, and
  selective restore;
- `VS-1821` initial core-service complexity and path-write hardening;
- `VS-1822` initial desktop view-model complexity cleanup;
- `VS-1828` supported dependency refresh;
- `VS-1829` first-run setup checklist;
- `VS-1830` duplicate changelog-ID release warning;
- `BUG-18058` macOS single-instance enforcement.

### 1.8.3 — Snapshot Compare and Change Intelligence

**Released:** 2026-07-16
**Tag:** `v1.8.3`
**Release PR:** #410
**Stable integration:** `ab0a27b`

Delivered:

- `VS-1809` snapshot comparison, changed-file navigation, text diffs, and
  change-intelligence signals;
- `VS-1831`–`VS-1836` release-script, explorer, snapshot, CLI, UI, and
  analyzer hardening;
- `VS-1837` release metadata alignment;
- `VS-1838` supported patch dependency refresh;
- `VS-1839` Avalonia 12.1 and .NET 10 UI stack;
- `VS-1840` app-wide security, nullability, lifecycle, CI, and performance
  hardening;
- `VS-1841`–`VS-1846` compare navigation, localization, density, and
  presentation refinement;
- `BUG-18059`–`BUG-18065` diagnostics, restore containment, diff recovery,
  credential prompts, diff presentation, folder picking, and large-diff fixes.

### 1.8.4 — Recovery Proof

**Released:** 2026-07-24
**Tag:** `v1.8.4`
**Release PR:** #440
**Stable integration:** `f3170e8`

Delivered:

- `VS-1810` non-destructive drills, reachable 3-2-1 guidance, explicit offsite
  confirmation, and protected-point recommendations;
- `VS-1847` strictly redacted, user-reviewed crash-report drafts;
- `VS-1848` local byte-level recovery proof, restore-plan simulation,
  deterministic evidence, and verified-point retention safety;
- `VS-1849` supported servicing dependency refresh;
- `VS-1850` curated themes and the rebuilt Appearance studio;
- `BUG-18066`–`BUG-18077` linked-content, destination identity, cancellation,
  upload, path, case-sensitivity, repeated crash review, theme, and Recovery
  lifecycle fixes.

---

## 1.8.5 — Recovery Confidence

**Status:** Released
**Tagline:** *Know before you need it.*
**Released:** 2026-08-02
**Tag:** `v1.8.5`
**Release PR:** #499
**Stable integration:** `464eab5`

### Release objective

Turn the existing Recovery capabilities into a direct, evidence-backed answer:

> Can I recover this project right now, why does VaultSync believe that, and
> what should I do next?

States take precedence over scores. A percentage may summarize evidence, but it
must never hide a missing, failed, stale, inferred, or unsupported check.

### Execution tickets

- [x] `VS-1851` `P0` Define the recovery-confidence state and evidence model.
  - Scope: represent current state, decisive blocker, evidence type, freshness,
    provenance, verification scope, drill scope, and recommended action.
  - Acceptance: every state is explainable without relying on color or an
    opaque percentage; measured, simulated, inferred, and user-confirmed
    evidence remain distinct.
- [x] `VS-1852` `P1` Add a project-level Recovery Inspector.
  - Scope: show the decisive state, reachability, credential, verification,
    restore-plan, drill, and offsite evidence with basis, freshness, limitations,
    and next action in one inspectable project card.
  - Acceptance: a user can explain the current recovery state and identify the
    next useful action without opening Settings or reading documentation.
- [x] `VS-1853` `P1` Add a Recovery Checklist and universal evidence actions.
  - Scope: backup created, destination reachable, integrity verified, restore
    plan valid, restore tested, and offsite status; expose the reason, evidence,
    and safe proof, test-restore, or protection action where applicable.
  - Acceptance: incomplete checks identify a safe corrective action and never
    present an opaque recovery score as sufficient evidence.
- [x] `VS-1854` `P0` Add a guided isolated restore drill.
  - Scope: select a recovery point and safe test folder, restore representative
    content, verify bytes, record file-open confirmation, and persist evidence.
  - Acceptance: the result explicitly states what was tested, what was skipped,
    and whether the operation was a simulation or a real restore.
- [x] `VS-1855` `P1` Record recovery evidence as first-class History events.
  - Scope: recovery proofs (including verification and availability), isolated
    restore drills, protected points, and evidence exports with source identity.
  - Acceptance: status changes can be traced to timestamped evidence.
- [x] `VS-1856` `P1` Upgrade the Recovery Evidence Report.
  - Scope: add app/build and source identity, project protection and drill
    results, redacted evidence methods and paths, unresolved reasons, report ID,
    and checksum.
  - Acceptance: the export is deterministic, redacted, portable, and describes
    limitations without implying guaranteed recovery.
- [x] `VS-1857` `P1` Extend first-backup completion through recovery proof.
  - Scope: distinguish backup completion from verification and test restore,
    with `Verify recovery`, `Run test restore`, and `Finish for now` actions.
  - Acceptance: onboarding progress survives dismissal and never marks recovery
    complete from a copy operation alone.
- [x] `BUG-18078` `P0` Keep onboarding guidance clear of its target controls.
  - Scope: keep guidance in a responsive card outside the full-window pointer
    route; retain visible Back, primary, and Continue later controls.
  - Acceptance: target pages remain interactive and the card stays bounded at
    narrow supported window sizes without dismissing the guide.
- [x] `BUG-18079` `P1` Preserve the Portuguese Dashboard count placeholder.
  - Scope: keep the localized weekly-snapshot hint aligned with the English
    format-argument contract.
  - Acceptance: localization validation reports no missing, extra, blank,
    duplicate, or placeholder-mismatched keys.
- [x] `VS-1858` `P1` Service and simplify the supported dependency baseline.
  - Scope: apply compatible storage and rendering patch updates, remove
    genuinely unused direct dependencies, document intentional compatibility
    pins, and keep vulnerability checks clean.
  - Acceptance: restore, warning-as-error builds, tests, NuGet vulnerability
    checks, and Windows, macOS, and Linux CI pass without losing notifications,
    charts, color editing, localization, secure storage, or CLI behavior.
- [x] `VS-1859` `P1` Publish the guided product walkthrough and current visual
  documentation.
  - Scope: document the complete app, refresh Recovery and onboarding visuals,
    and keep a reproducible no-key narration and caption workflow.
  - Acceptance: the repository contains current screenshots, guided-tour help,
    and a maintainable walkthrough production path.
- [x] `VS-1860` `P0` Harden unsigned release integrity and private local data.
  - Scope: bind installers, patch manifests, and patch archives to GitHub asset
    digests and exact sizes; reject unsafe archive paths and links; restrict
    Unix configuration and application-data permissions; preserve immutable
    workflow action pins; reduce macOS native payload size without mixing ABIs.
  - Acceptance: tampered or unverified updates fail closed, private Unix data
    is owner-only, security regression tests pass, vulnerability checks remain
    clean, and thinned macOS builds pass a real launch test.
- [x] `BUG-18080` `P0` Reject impossible backup-target capacity readings.
  - Scope: use the runtime filesystem API on macOS and validate total/free byte
    relationships before computing or enforcing a free-space percentage.
  - Acceptance: capacity percentages stay within zero and one hundred; invalid
    readings disable the threshold check instead of reporting negative space.
- [x] `BUG-18081` `P1` Remove avoidable view-binding errors from normal use.
  - Scope: bind virtualized project, backup, destination, and credential
    templates through stable named view roots and expose null-safe diff state.
  - Acceptance: a clean startup and ordinary page construction produce no
    missing-ancestor or null selected-diff binding diagnostics.
- [x] `BUG-18082` `P0` Keep CLI self-tests out of production metadata.
  - Scope: use a unique system-temporary database and workspace by default,
    while retaining an explicit `--db` path for intentional integration tests.
  - Acceptance: success, failure, and cancellation clean isolated state; an
    ordinary self-test never inserts a project or snapshot into the user store.
- [x] `BUG-18083` `P0` Keep first-run onboarding interactive with the app.
  - Scope: replace the screen-covering guide with a compact card that leaves
    its target page usable and retains Back, Continue later, and primary actions.
  - Acceptance: setup can continue without dismissing the guide, including at
    narrow supported window sizes.

### Explicitly out of scope

- disk or partition cloning;
- bootable recovery media;
- native cloud/object-storage destinations;
- standalone restore application;
- major navigation replacement;
- project groups unless all release-critical Recovery work is complete.

### Release gates

- state-model unit and transition coverage;
- real isolated restore-drill test for folder and archive backups;
- encrypted and unavailable-destination evidence tests;
- stale-evidence and unsupported-check presentation;
- deterministic report/checksum validation;
- onboarding overlap tests at supported scale and width breakpoints;
- Windows, macOS, and Linux build/test gates.

### Unsigned distribution policy

Direct desktop packages are intentionally unsigned because paid platform
signing programs are not part of the supported release budget. Signing and
notarization are therefore not a `1.8.5` release gate. Every direct release must
instead publish through the official repository, expose SHA-256 asset digests,
verify updater downloads before execution, document SmartScreen and Gatekeeper
warnings, and fail closed when integrity metadata is missing or inconsistent.

---

## 1.8.6 — Everyday Clarity

**Status:** Released
**Tagline:** *Powerful when needed. Obvious by default.*
**Released:** 2026-08-10
**Tag:** `v1.8.6`
**Release PR:** #532
**Stable integration:** `430dc15` / PR #539
**Published assets:** 18 qualified assets on 2026-08-10

Delivery note: `1.8.6` proceeds directly to the stable release after
qualification. It does not have a beta build or prerelease GitHub release.

- [x] `VS-1861` `P0` Replace the current overlay tour with task-based first-run
  setup around source, destination, schedule, review, and recovery verification.
  - Scope: use a resumable setup workspace and contextual next actions instead
    of a modal screen-covering tour; preserve skip, defer, restart, keyboard,
    scaling, and screen-reader paths; measure completion only from real app
    state.
  - Acceptance: a new user can create, verify, and understand one recoverable
    backup without hunting through unrelated Settings or having guidance cover
    the control it describes.
  - Exit rule: if usability testing cannot make the guided flow faster and
    clearer than the ordinary app, remove forced onboarding and retain only a
    first-run checklist, sample-safe defaults, and discoverable help.
- [x] `VS-1862` `P1` Add a dedicated Schedule experience with modes, quiet
  hours, next run, and delay explanations.
- [x] `VS-1863` `P1` Reorganize Dashboard hierarchy around protection,
  activity, required actions, next run, and latest verified recovery point.
- [x] `VS-1864` `P1` Surface consistent scanning, hashing, writing, verifying,
  retrying, queued, and waiting states.
- [x] `VS-1865` `P1` Make project edit, pause, removal, stored-data deletion,
  repository assignment, inclusions, and exclusions explicit.
- [x] `VS-1866` `P1` Standardize backup, snapshot, restore-point,
  verification, known-good, protected, and drill terminology with contextual
  help.
- [x] `VS-1867` `P1` Complete accessibility and destructive-action preview
  work across primary workflows.
- [x] `VS-1811` `P2` Add project groups and group health if the core
  experience scope is complete. _(Existing issue #363.)_

Project folders completed after the core usability scope as persistent folders,
not inferred tag views. A project has one explicit folder assignment; folders
expand to show their projects and support deliberate snapshot, backup, pause,
and resume actions without replacing per-project controls. Renaming preserves
membership, and deleting a folder moves its projects to Ungrouped without
deleting source files, snapshots, or backups. Schedule, Backups, Recovery, and
History carry the same folder identity.

- [x] `BUG-18090` `P0` Restrict rendered rich-text navigation to approved web,
  mail, and Store URI schemes.
- [x] `BUG-18091` `P1` Refresh Backups when project tags, external identity, or
  folder membership changes.
- [x] `BUG-18092` `P1` Surface previously silent cache and deferred-backup
  background failures in diagnostics.

---

## 1.8.7 — Trust and Portability

**Status:** Released on 2026-08-21 as `v1.8.7`.
**Tagline:** *Show the proof.*
**Stable target:** 2026-08-24
**Working branch:** `release/1.8.7`
**Integration target:** `Dev`

The shipped behavior is summarized in `CHANGELOG.md` and `docs/WHATS_NEW.md`.
Durable repository and cross-machine contracts remain in
`docs/REPOSITORY_FORMATS.md` and `docs/CROSS_MACHINE_SAFETY.md`.

Minor releases target a weekly train and must not remain open longer than two
weeks after the preceding Stable release. Release-blocking safety and regression
work stays in the active train; incomplete non-blocking polish moves forward to
the next minor rather than silently extending the release. Major releases begin
after the planned minor train is complete and use explicit beta qualification.

- [x] `VS-1871` `P1` Expose build, channel, commit, runtime, architecture,
  package, and update-source information.
  - Scope: define one build-information contract used by the desktop About and
    diagnostics surfaces plus machine-readable CLI output; distinguish version,
    channel, commit, runtime, architecture, package kind, update source, and
    whether the build is official without treating unsigned packages as signed.
  - Acceptance: a user or support bundle can identify the exact running build
    without inspecting filenames, and unavailable values are shown as unknown
    rather than guessed.
  - Completed 2026-08-17: one schema-versioned record now drives Settings copy,
    startup diagnostics, support bundles, recovery reports, and CLI JSON. Release
    publishes stamp the source commit and distribution facts; unstamped or
    incomplete builds cannot present themselves as official.
- [x] `VS-1872` `P0` Publish artifact checksums and a machine-readable release
  manifest from one release source of truth.
  - Scope: generate version, channel, tag, commit, compatible predecessors,
    asset names, platform, architecture, package kind, byte size, and SHA-256
    from the artifacts that are actually published; keep the manifest itself
    outside its own digest set and validate every consumer against one schema.
  - Acceptance: changing an asset, version, or digest makes release validation
    fail, while an offline user can validate every downloaded package using the
    published manifest and documented commands.
- [x] `VS-1873` `P1` Generate and publish a Software Bill of Materials and
  build provenance where supported.
  - Scope: create an SBOM for each self-contained platform artifact, attest the
    published artifact rather than an intermediate build directory, and expose
    online and offline verification instructions.
  - Acceptance: SBOM schemas validate, provenance binds each package to the
    repository, workflow, and commit that produced it, and verification is
    exercised in the release-candidate gate.
  - Completed 2026-08-21: final manifest-listed packages receive validated SPDX
    2.3 documents tied to their exact SHA-256 and RID-specific dependency graph.
    A commit-pinned GitHub action attests final package provenance and each SBOM;
    candidate automation exercises both API-backed and downloaded-bundle trust
    and passed manifest, SBOM, online-attestation, and offline-bundle verification
    for every supported package.
- [x] `VS-1874` `P1` Export a portable, checksummed Recovery Evidence Package.
  - Scope: package a versioned JSON record, readable report, package manifest,
    checksums, build identity, recovery state, drill evidence, and repository
    identity without backup payloads, credentials, encryption secrets, or raw
    unrestricted local paths.
  - Acceptance: repeated exports of the same evidence are deterministic,
    tampering is detected, schema compatibility is explicit, and the package
    can be inspected without VaultSync.
  - Completed 2026-08-20: Recovery exports now produce one ZIP with canonical
    JSON, readable Markdown, a versioned manifest, and a standard SHA-256 index.
    Repository identities are pseudonymous and local paths are redacted;
    validation rejects altered, missing, duplicate, traversing, unexpected, or
    unsupported content.
- [x] `VS-1875` `P1` Strengthen explicitly redacted support bundles.
  - Scope: define an allowlisted bundle schema, path pseudonymization, secret
    denylist, size limits, and a review screen that lists every included file
    and category before export.
  - Acceptance: automated fixtures containing credentials, tokens, passwords,
    user paths, and encryption material cannot leak them; users can cancel or
    remove optional sections before the archive is written.
  - Completed 2026-08-21: support exports use a generated-file allowlist,
    bounded sanitized diagnostic and telemetry inputs, path and identity
    pseudonyms, structured and configured-secret redaction, a SHA-256 manifest,
    and an explicit review where optional sections can be removed or cancelled.
- [x] `VS-1876` `P1` Document repository layouts, manifests, encryption
  envelopes, compatibility, and emergency recovery expectations.
  - Scope: document supported repository records and versions, portable versus
    machine-local fields, encryption descriptors, legacy behavior, manual
    recovery, locks and leases, release verification, and failure recovery.
  - Acceptance: documentation matches executable schemas and tests, includes a
    clean-machine recovery path, and states every known compatibility limit.
  - Completed 2026-08-21: repository-format, cross-machine, metadata-sync,
    disaster-recovery, updater, and release guidance now cover schemas 1–3,
    portability, leases, merge/rollback, clean-machine inspection, emergency
    restore, release integrity, provenance, and unsigned-package limitations.
- [x] `VS-1877` `P0` Add source-machine identity, repository writer locking,
  and explicit dual-boot/concurrent-writer guidance.
  - Scope: use a durable installation identity and a repository-scoped lease
    with owner, operation, nonce, heartbeat, expiry, and application version;
    allow safe read-only inspection, explicit stale takeover, and diagnostic
    evidence without relying on process-local semaphores or machine names.
  - Acceptance: two 1.8.7 clients cannot write concurrently, interrupted leases
    recover predictably, NAS/SMB and clock-skew cases are covered, and the UI
    states that pre-1.8.7 clients cannot cooperate with the lease protocol.
  - Completed on the 1.8.7 release branch on 2026-08-16 in PR #546, including
    per-destination owner inspection and explicit nonce-bound stale takeover.
- [x] `VS-1878` `P1` Synchronize website, updater, changelog, Store metadata,
  badges, and public roadmap from canonical release metadata.
  - Scope: make public and in-app release consumers derive from or validate
    against the canonical release contract, including dry-run generation before
    publication.
  - Acceptance: CI rejects inconsistent public metadata and one unpublished
    release-candidate run produces every expected consumer without publishing.
  - Completed 2026-08-21: a schema-versioned release contract validates the
    desktop, CLI, installer, Store manifest, updater guidance, changelog,
    What’s New, website fallback, release page, roadmap, tag, date, branches,
    and qualified predecessor. A deterministic command renders public, Store,
    and release-summary outputs without publishing; CI and release assets reject
    drift, while the website refreshes the latest stable tag from GitHub.
- [x] `VS-1879` `P0` Replace two-way cross-machine settings import with a
  versioned, reviewable, and reversible merge contract.
  - Scope: persist a durable writer identity, per-record revision and base
    revision, field-level portable-value provenance, and an explicit merge plan;
    classify local-only fields separately, keep imports preview-only until the
    user confirms conflicts, and make Keep local publish or remember a durable
    resolution instead of rediscovering the same conflict.
  - Acceptance: independent edits on two machines never silently overwrite one
    another; non-overlapping changes merge, overlapping changes show old, local,
    and remote values with timestamps and writers; accepting either side is
    durable and auditable; the operation can be undone before the next write.
  - Completed 2026-08-21 in PR #546: durable per-source merge bases,
    field-level three-way planning, automatic non-overlapping merges, and
    resolution results that retain independent edits are implemented and
    tested. Guarded repository writes and schema-version-3 base/provenance and
    resolution export followed on 2026-08-17, together with Base/local/remote
    presentation and bounded undo that expires after the next portable write.
    Reviewed decisions now run through one core service, and a file-backed
    two-installation qualification proves convergence, conflict preservation,
    restart durability, repeat-import suppression, undo, and later convergence.
- [x] `VS-1880` `P1` Simplify and standardize shared application code without
  changing user-visible behavior.
  - Scope: consolidate repeated retry, path, serialization, status, dialog,
    lifecycle, and projection logic behind focused tested primitives; decompose
    oversized backup, metadata, Dashboard, Settings, Projects, and history
    orchestration; remove confirmed dead code; and document the few intentional
    platform-specific duplications that cannot safely share an implementation.
  - Acceptance: every touched behavior retains regression coverage, no new
    Sonar duplication is introduced, the repository duplication baseline falls
    release over release, all remaining duplicated blocks are reviewed and
    justified or tracked, and builds remain warning-free on every supported
    platform.
  - Completed 2026-08-21: shared metadata-export leases, mount parsing and
    validation, preset resolution, theme calculations, retry paths, and release
    utilities replaced repeated implementations with regression-tested
    primitives. Sonar reports `0.0%` duplication on new code and the branch-wide
    duplication density fell from the Stable baseline of `2.5%` to `1.9%`;
    release builds remain warning-free.

### Confirmed defects entering 1.8.7

- [x] `BUG-18098` `P1` Preserve complete wrapped roadmap ticket titles, scope,
  and acceptance text when synchronizing GitHub issues and Project entries.
  - Acceptance: parser fixtures cover multiline titles and nested scope bullets,
    and a dry run reports exact changes without rewriting valid issue contracts.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18099` `P0` Service the .NET runtime and coordinated Microsoft
  packages to the security-fixed `10.0.11` baseline or newer validated patch.
  - Acceptance: all current runtime-pack Dependabot alerts are closed, direct
    and runtime-pack vulnerability audits agree, and self-contained packages on
    every supported RID contain the qualified runtime patch.
  - Completed: SDK `10.0.303`, runtime `10.0.11`, and coordinated Microsoft
    packages were pinned on 2026-08-12; unused cross-RID restore declarations
    were removed, CI audits a real self-contained publish, and release jobs
    verify the runtime embedded in every supported RID.
- [x] `BUG-18100` `P0` Restore the permanent `Dev` branch and prevent Stable
  promotion merges from automatically deleting it.
  - Completed: `Dev` was restored at the exact `v1.8.6` Stable commit on
    2026-08-12 and automatic head-branch deletion was disabled.
- [x] `BUG-18101` `P0` Stop cross-machine metadata import from applying
  unreviewed settings or repeatedly resurfacing a rejected remote edit.
  - Scope: encryption policy and key references, auto-backup state, avatar
    color, tombstones, and all existing conflict fields must follow an explicit
    portability and conflict policy; Keep local must be durable.
  - Acceptance: imports do not silently apply machine-local key references or
    destructive tombstones, every changed portable field appears in preview,
    writer attribution is record-specific, and resolved conflicts stay resolved.
  - Completed on the 1.8.7 release branch on 2026-08-16 with version-2 project
    writer/revision records, durable conflict decisions, complete portable-field
    review, local-only key and destination handling, and destructive-import gates.
- [x] `BUG-18102` `P0` Prevent deferred metadata replay from overwriting a
  destination that changed while it was unavailable.
  - Acceptance: deferred stores are lease-protected, flush at most once into an
    empty metadata destination, and remain preserved for merge review when the
    destination already contains metadata.
  - Completed on the 1.8.7 release branch on 2026-08-12 together with durable
    writer protection for every existing metadata export and tombstone path.
- [x] `BUG-18103` `P1` Modernize outdated utility windows and restore theme
  consistency across Snapshot Explorer, metadata-import review, and updater UI.
  - Acceptance: the utility windows use the current compact layout and dynamic
    theme resources without regressing browsing, preview, import, or update
    behavior.
  - Completed on the 1.8.7 release branch on 2026-08-13 in PR #546.
- [x] `BUG-18104` `P0` Correct stale preset exclusions and eliminate Windows
  preset-resolution drift.
  - Acceptance: current generated state is excluded, shared editor and Git
    control files remain protected, live `.git` internals remain gated by
    `VS-1801`, unsupported negation rules are absent, and every backup path uses
    the shared preset resolver with regression coverage.
  - Completed on the 1.8.7 release branch on 2026-08-13 in PR #546.
- [x] `BUG-18105` `P1` Prevent metadata-import previews from double-counting
  projects and backups represented by both metadata and legacy folders.
  - Acceptance: a preview reports each project, snapshot, and backup once,
    remains read-only, and repeated previews return the same result.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18106` `P1` Normalize credential-free macOS SMB mount diagnostics.
  - Acceptance: mount errors contain neither raw nor URL-escaped passwords,
    replace known credential-bearing share URLs with their credential-free
    display identity, and preserve unrelated diagnostic text.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18107` `P0` Export snapshot tombstones only for snapshots actually
  deleted during metadata import.
  - Acceptance: snapshots retained by local backups and unknown remote snapshot
    IDs never produce deletion tombstones; each locally deleted unreferenced
    snapshot produces exactly one tombstone.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18108` `P1` Stop repeated immutable updater manifest downloads.
  - Acceptance: canonical and platform patch manifests are reused across
    application restarts only when their release URL, exact size, and trusted
    SHA-256 identity still match; tampered and linked entries fail closed.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18109` `P0` Bound disposable local storage and reject unbacked
  macOS managed mount paths.
  - Acceptance: startup cleanup applies tested age and size limits only to
    re-creatable VaultSync data; databases, configuration, credentials,
    backups, and mount contents remain outside cleanup; a managed mount path
    cannot accept backup bytes unless SMB or NFS is currently mounted.
  - Completed on the 1.8.7 release branch on 2026-08-15 in PR #546.
- [x] `BUG-18110` `P1` Complete the recovery and workflow localization pass.
  - Acceptance: Recovery evidence, repository-writer controls, History,
    backup-widget, picker, verification, and restore text use maintained locale
    keys; responsive evidence cards remain readable in every theme.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.
- [x] `BUG-18111` `P0` Close the remaining Sonar safety and stale-branch defects.
  - Acceptance: recovery exports avoid public temporary roots, cache cleanup is
    limited to private application storage, all retry mounts are cleaned up,
    and unreachable analysis branches are removed.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.
- [x] `BUG-18112` `P0` Keep passive destination work from unlocking credentials.
  - Acceptance: startup, maintenance, metadata, cleanup, and history probes
    reuse already-mounted destinations but never read Keychain or establish a
    new mount; explicit tests and backups retain auto-mount behavior.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.
- [x] `BUG-18113` `P0` Correct macOS launch-on-login placement. _(Issue #559.)_
  - Acceptance: the LaunchAgent lives under the actual user home, the erroneous
    Documents path is removed safely, and startup synchronization does not
    kickstart a duplicate app process.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.
- [x] `BUG-18114` `P0` Make macOS bundle identity and updates coherent.
  _(Issues #560 and #561.)_
  - Acceptance: both DMGs contain `VaultSync.app` and an Applications shortcut;
    1.8.7 uses a full-DMG migration, future patches address the complete bundle,
    and installed version metadata is verified before success.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.
- [x] `BUG-18115` `P0` Clear the release-SBOM security and backup-cleanup quality gate.
  - Scope: confine SBOM filesystem access to the approved build workspace,
    reject path-bearing artifact/index filenames, and make backup destination
    cleanup explicit across credential retries.
  - Acceptance: traversal attempts fail before filesystem access, valid SBOM
    generation and validation remain deterministic, and every retained mount
    resolution is cleaned exactly once.
  - Completed on the 1.8.7 release branch on 2026-08-20 in PR #546.

### Delivery sequence

1. **12–16 August:** contracts, issue repair, release manifest, serviced runtime,
   machine identity, writer leases, and the first three-way merge slice.
2. **17–19 August:** finish guarded cross-machine writes, provenance, resolution
   export, bounded undo, and two-machine safety fixtures.
3. **20–21 August:** build identity, platform SBOM/provenance, Recovery Evidence
   Package, and reviewed support export.
4. **22 August:** repository and public metadata synchronization plus bounded
   code cleanup.
5. **23 August:** unpublished stable-candidate qualification across supported
   platforms, upgrade paths, storage, localization, accessibility, and security.
6. **24 August:** merge through `Dev` to `Stable`, publish, verify, and close the
   milestone.

### Release gates

- every published asset is represented by an exact size and SHA-256 digest;
- platform SBOMs validate and build attestations verify online and offline;
- two 1.8.7 clients cannot write concurrently to one repository;
- divergent cross-machine edits are previewed and resolved without silent loss;
- upgrades from 1.8.6 preserve local projects, repositories, and recovery data;
- support and evidence exports pass adversarial privacy and tamper tests;
- all maintained translations, themes, accessibility paths, SonarQube, CodeQL,
  dependency audits, and supported-platform builds pass.

Signing and notarization remain desirable trust work, but availability and cost
must not make truthful checksums, manifests, SBOMs, or provenance optional.

---

## 1.8.8 — Chronicle Stabilization

**Status:** Released on 2026-09-02 (`v1.8.8`)
**Tagline:** *A stable foundation for larger recovery.*
**Planning started:** 2026-08-24
**Stable target:** 2026-09-01
**Maximum date:** 2026-09-04
**Working branch:** `release/1.8.8`
**Integration target:** `Dev`

The completed scope is retained below. Release highlights are in
[the changelog](CHANGELOG.md) and [What's New](docs/WHATS_NEW.md#188).
The obsolete kickoff document has been retired.

- [x] `VS-1823` `P0` Establish large-history and high-file-count performance
  budgets with repeatable benchmarks. _(Existing issue #382.)_
- [x] `VS-1821` `P1` Finish backup and metadata orchestration decomposition
  needed for fault isolation. _(Active: snapshot creation, deferred-hash progress,
  checkpoint telemetry, and native-copy execution now use focused boundaries;
  release scope completed for issue #380.)_
- [x] `VS-1822` `P1` Finish oversized desktop view-model decomposition needed
  for fault isolation. _(Issue #381; release-scope boundaries and qualification
  are complete.)_
- [x] `VS-1881` `P0` Run the complete Windows, macOS, and Linux release matrix.
- [x] `VS-1882` `P0` Harden interruption, cancellation, archive corruption,
  retention, migration, and clean-state recovery. _(Active: plain and encrypted
  compression interruption is qualified, and encryption observes cancellation
  between copied chunks; restart cleanup now rejects invalid resume checkpoints;
  verification cancellation now propagates; interrupted portable-metadata exports
  roll back atomically; scan and plain/encrypted upload cancellation are qualified;
  exact 1.8.7 repository/configuration state, clean-machine metadata recovery,
  and final release-scope lifecycle boundaries are qualified.)_
- [x] `VS-1883` `P1` Close localization, accessibility, scaling, contrast, and
  narrow-layout defects.
- [x] `BUG-18116` `P1` Prevent unintended horizontal page and dialog scrolling
  while preserving purpose-built file, diff, and log panes. _(Issue #569;
  shared and explicit scroll policies are implemented and runtime qualification
  is complete.)_
- [x] `BUG-18117` `P0` Confine retention deletion across filesystem links and
  preserve the indexed restore point when the selected backup root is unsafe or
  cannot be deleted. _(Issue #570; delivered on the release branch and awaiting
  integration through #568.)_
- [x] `BUG-18118` `P0` Fail archive and managed-copy backups when a required
  snapshotted source file disappears or becomes unreadable instead of publishing
  an incomplete restore point. _(Issue #571; delivered on the release branch and
  awaiting integration through #568.)_
- [x] `BUG-18119` `P1` Isolate decrypted-open temporary workspaces between app
  processes so shutdown, manual lock, and stale cleanup preserve work owned by
  another live instance. _(Issue #572; delivered on the release branch and
  awaiting integration through #568.)_
- [x] `BUG-18120` `P0` Confine startup cleanup and reclaimed-size inspection to
  VaultSync-owned disposable trees without traversing linked children.
  _(Issue #577; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18121` `P1` Remove crash-abandoned verified release-cache temporary
  writes using an exact, age-bounded filename contract.
  _(Issue #579; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18122` `P1` Remove abandoned installation-identity and credential-index
  atomic writes without selecting their durable files or unrelated content.
  _(Issue #580; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18123` `P1` Remove crash-abandoned sanitized support-bundle staging
  trees without selecting completed exports or unrelated directories.
  _(Issue #581; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18124` `P1` Bound app-created telemetry ZIP accumulation in temporary
  storage using an exact 30-day and 100 MB retention contract.
  _(Issue #582; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `VS-1884` `P1` Service supported dependencies, installers, updater, and
  prior-version compatibility.
  _(Issue #491; complete. The 2026-08-26 audit found no vulnerable or directly
  outdated packages; reviewed transitive and legacy dependencies remain
  constrained by the supported Avalonia and Windows notification stacks.)_
- [x] `VS-1885` `P1` Resolve the remaining release-automation static-analysis
  findings without weakening fail-closed Project date and work-ID integrity.
  _(Issue #573; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `VS-1886` `P1` Bound archive and support-package memory pressure by
  reusing sequential copy buffers and streaming manifest hashes.
  _(Issue #578; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `VS-1887` `P1` Make guided setup actionable and move Guide and Schedule
  progress queries off the UI thread with stale/coalesced-result handling.
  _(Issue #583; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `VS-1888` `P1` Resolve remaining core Sonar annotations with async I/O,
  cohesive repository writes, and focused complexity boundaries.
  _(Issue #607; final-head Sonar and CodeQL are green and integration through
  #568 remains.)_
- [x] `VS-1889` `P1` Qualify multi-version patch bases per platform without
  weakening exact-version or managed-file safety. _(Linux 1.8.2, 1.8.3, 1.8.5,
  and 1.8.6 are candidates; the release build omits any base whose published
  managed inventory is not a subset of the target, preserving installer
  fallback. Issue #613; integration through #568 remains.)_
- [x] `BUG-18125` `P1` Prevent predictable encrypted-restore staging collisions
  and preserve existing output when authentication fails.
  _(Issue #584; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18126` `P1` Reject OS temporary-directory prefix collisions when
  resolving decrypted-workspace cleanup roots.
  _(Issue #585; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18127` `P0` Keep overlapping backup cancellation registrations
  isolated so an older run cannot disable cancellation of its replacement.
  _(Issue #588; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18128` `P1` Prevent active release branches from launching duplicate
  or unbounded Sonar analysis runs.
  _(Issue #589; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18129` `P0` Publish directory scan-cache state only after hashing and
  snapshot persistence succeed.
  _(Issue #590; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18130` `P1` Run bounded CI, CodeQL, and quality gates once per
  release-branch change while retaining post-merge checks.
  _(Issue #591; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18131` `P0` Skip linked child paths during snapshot scanning and
  invalidate caches created under the older traversal policy.
  _(Issue #592; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18132` `P0` Propagate cancellation raised during destination-file
  verification instead of converting it into a completed mismatch.
  _(Issue #593; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18133` `P0` Make restore and sandbox-apply cancellation transactional
  so overwritten files roll back and partial target state is not published.
  _(Issue #594; focused tests and final hosted gates pass; integration through
  #568 remains.)_
- [x] `BUG-18134` `P0` Observe metadata cancellation before local repository or
  portable-store writes begin. _(Issue #598; pre-write cancellation plus atomic
  portable-export and recoverable schema/legacy import rollback are implemented;
  final hosted gates pass and integration remains open.)_
- [x] `BUG-18135` `P0` Keep the backup success commit internally consistent when
  cancellation arrives from the final progress notification. _(Issue #599;
  implemented with a focused regression test and awaiting integration through
  #568.)_
- [x] `BUG-18136` `P0` Reject a partial scan when cancellation arrives while the
  final filesystem entry is processed. _(Issue #600; implemented with a focused
  regression test and awaiting integration through #568.)_
- [x] `BUG-18137` `P0` Revalidate backup data after upload and immediately before
  metadata publication so destination loss cannot create a dangling success row.
  _(Issue #601; implemented with a focused regression test and awaiting
  integration through #568.)_
- [x] `BUG-18138` `P0` Preserve rollback evidence with an actionable location
  when a vanished restore destination prevents automatic recovery. _(Issue #602;
  implemented with a focused regression test and awaiting integration through
  #568.)_
- [x] `BUG-18139` `P0` Defer retention metadata deletion while the destination
  root is unavailable or an app-managed mount is disconnected. _(Issue #603;
  implemented with a focused regression test and awaiting integration through
  #568.)_
- [x] `BUG-18140` `P0` Validate deferred metadata after replay and retain the
  complete queue when the destination disappears before commit. _(Issue #604;
  implemented with deterministic replay and cleanup tests and awaiting
  integration through #568.)_
- [x] `BUG-18141` `P1` Keep metadata-conflict resolution and backup-index repair
  busy state independent. _(Issue #605; implemented with focused command-state
  tests and awaiting integration through #568.)_
- [x] `BUG-18142` `P1` Remove failed complete-installer downloads when the
  operation exits. _(Issue #606; implemented with focused filesystem tests and
  awaiting integration through #568.)_
- [x] `BUG-18143` `P1` Make cancellation performance qualification deterministic
  on small hosted runners. _(Issue #608; implemented with a dedicated measured
  worker; all hosted profiles pass and integration through #568 remains.)_
- [x] `BUG-18144` `P1` Keep an explicit or test-scoped configuration directory
  from opening the normal per-user database by default. _(Issue #609; isolated
  macOS startup and focused tests pass; integration through #568 remains.)_
- [x] `BUG-18145` `P1` Keep metadata-conflict comparisons readable without
  horizontal overflow in narrow windows. _(Issue #610; discovered during the
  release matrix; stacked comparison rows, focused policy coverage, and direct
  macOS 900×700 qualification pass; integration through #568 remains.)_
- [x] `BUG-18146` `P1` Populate tray backup and snapshot menus from registered
  repository projects before any project page has loaded. _(Focused projection
  coverage and an isolated macOS startup profile confirm the project appears;
  issue #611 and integration through #568 remain.)_
- [x] `BUG-18147` `P0` Keep Linux running until Debian installer authentication
  and protected patch-helper authorization actually complete. _(Cancelled or
  failed privilege prompts now preserve the running app; successful package
  installs close only after `apt-get` exits successfully; issue #612 and
  integration through #568 remain.)_
- [x] `BUG-18148` `P1` Keep complete script-test discovery compatible with the
  macOS system Python instead of requiring a separately installed newer runtime.
  _(Issue #614; postponed annotations preserve behavior and restore the local
  release gate.)_
- [x] `BUG-18149` `P0` Restore the required Sonar security rating after the
  updater and multi-base changes. _(Issue #615; async helper writes, focused
  patch-builder and launcher boundaries, and HTTPS-only release redirects clear
  all eight new-code findings and the hosted quality gate is green.)_
- [x] `BUG-18150` `P0` Reject historical patch inventories whose target identity
  does not match the requested base or whose managed paths collide by case.
  _(Issue #616; focused qualification tests pass.)_
- [x] `BUG-18151` `P1` Correct stale updater guidance so the documented 1.8.8
  base-version contract matches conditional Linux multi-version qualification.
  _(Issue #617; delivered on the release branch and awaiting integration through
  #568.)_
- [x] `BUG-18152` `P0` Prefer native Wayland automatically while retaining X11
  for Xorg and fallback, and keep Linux top-level composition opaque.
  _(Issue #618; implemented and verified on the release branch with native
  Wayland protocol traffic in a live Wayland session.)_

The mandatory exit matrix includes plain and encrypted backup/restore,
clean-machine recovery, interruption, destination disconnection, corruption
detection, retention safety, patch fallback, prior-version restore
compatibility, and smoke tests on all supported operating systems.

---

## 1.8.11 — Reliability & Maintenance

**Status:** Published on 2026-12-10 as `v1.8.11`.
**Working branch:** `release/1.8.11` (from Stable)
**Previous version:** 1.8.10

- [x] `VS-1898` `P1` Qualify maintenance release and updater migration readiness.
  [Issue #906](https://github.com/ATAC-Helicopter/VaultSync/issues/906), [PR #907](https://github.com/ATAC-Helicopter/VaultSync/pull/907).
  - Scope: dual-owner updater allowlist; backport BUG-19059 (#903) and AppImage fixes (#899); Dependabot alignment with the 1.9.0 candidate; release identity and qualification.
  - Acceptance: exact candidate source passes CI, dependency compatibility (including existing SQLite and native rendering), and actual 1.8.10 upgrade qualification; old and new official release URLs validate; untrusted URLs and modified assets fail closed. No merge, publication or transfer until separately authorized.
  - Preserve separate 1.9 development; forward-port maintenance changes without importing 1.9 work into Stable.

See [candidate contract](docs/RELEASE_1.8.11.md).

---

## 1.8.10 — Security and dependency maintenance

**Status:** Published on 2026-11-15 as `v1.8.10`.
**Original planning target:** 2026-11-14
**Current stable:** 1.8.10 (2026-11-15)
**Working branch:** `release/1.8.10` (prepared from `Stable`)
**Previous version:** 1.8.9
**Scope:** Serviced .NET 10 runtime/SDK, reviewed dependency and workflow updates, and independently validated safety maintenance. No 1.9 system recovery features or format changes.

The planning date does not override release qualification, real-platform testing,
updater predecessor verification, publication provenance or the confidential
reporting and coordinated-disclosure process in `SECURITY.md`.
The [published release](https://github.com/ATAC-Helicopter/VaultSync/releases/tag/v1.8.10)
records the delivered scope and native updater qualification. Retain the
[historical candidate contract](docs/RELEASE_1.8.10.md) as preparation evidence.

---

## 1.8.9 — Bug fixes and everyday polish

**Status:** Released on 2026-09-16 as `v1.8.9`; tracking closed on maintainer instruction 2026-09-18
**Tagline:** *Keep your place. Work with clarity.*
**Released:** 2026-09-16
**Tag:** `v1.8.9`
**Stable integration:** `ec3ba18` / PR #667
**Planning started:** 2026-09-05
**Stable target:** 2026-09-09
**Maximum date:** 2026-09-16
**Working branch:** `release/1.8.9`
**Integration target:** `Dev`
**Primary patch predecessor:** `1.8.8`, native executable upgrade matrix passed; interactive walkthrough pending

The [release contract](docs/RELEASE_1.8.9.md) records implementation evidence
and outstanding gates. Existing backup formats remain unchanged. Larger
recovery features stay in the 1.9 family. Checked implementation items are integrated through [PR #634](https://github.com/ATAC-Helicopter/VaultSync/pull/634)
and [promotion #660](https://github.com/ATAC-Helicopter/VaultSync/pull/660).
The owner [approved a documented maintainer exception](https://github.com/ATAC-Helicopter/VaultSync/pull/634#issuecomment-5694495168)
for required review and missing interactive/Store-runtime checks; those checks
remain incomplete in VS-1894. The initial Stable build at `adafac380df41a29552929fbd451ddd36c9d9139`
is superseded by the BUG-18176 safety fix. Rebuild every final asset from the
subsequent Stable merge; the canonical manifest records its exact source commit.
Checked items represent implementation integrated into Dev or Stable, not public release or every manual check. Final source and asset qualification evidence stays in VS-1894 and the canonical manifest.

- [x] `BUG-18176` `P0` Preserve user files during CLI doctor write probes.
  [Issue #664](https://github.com/ATAC-Helicopter/VaultSync/issues/664).
  Replace fixed probe filenames with unique, exclusively created, stream-owned temporary files. Drain both redirected sync-tool output streams concurrently to prevent help-output hangs. The isolated regression reproduced existing-file deletion before the fix; all five new CLI cases pass afterward. Local suites pass 924 .NET and 100 script tests; hosted Windows, Linux, macOS, CodeQL and Sonar checks pass on #665, integrated into Dev with all three source commits preserved. Sonar PR coverage is 82.4%; the existing branch baseline remains unchanged. Final Stable build and native asset evidence is tracked in VS-1894 and the canonical manifest.

- [x] `BUG-18155` `P1` Preserve backup group expansion and loaded history during refreshes.
  [Issue #628](https://github.com/ATAC-Helicopter/VaultSync/issues/628).
  Backup actions rebuild project groups and reset their expansion and pagination. Reconcile groups by project ID, retain loaded row depth, update summaries in place, and explicitly bind expansion two-way. Regression tests pass locally. A populated macOS walkthrough preserves the exact viewport, non-first expanded group, and loaded depth after deleting its newest backup; cancellation, background completion, remaining platform, and keyboard-focus checks stay in VS-1894. Integrated into Stable; deferred desktop qualification remains in VS-1894.

- [x] `BUG-18156` `P1` Preserve surviving UI rows during collection refreshes.
  [Issue #629](https://github.com/ATAC-Helicopter/VaultSync/issues/629).
  The shared collection helper replaces a surviving item when inserting a row before it. Insert without replacing survivors and remove full collection resets from Projects and backup project summaries. Verify insertion, reorder, removal, and empty-list transitions without Reset notifications. Local regression tests pass; integration is complete; deferred desktop checks remain in VS-1894.

- [x] `BUG-18157` `P1` Retain selected project identity after refreshed models are rebuilt.
  [Issue #630](https://github.com/ATAC-Helicopter/VaultSync/issues/630).
  Backup deletion rebuilt every project-summary row, allowing the list control to lose the selected object and open the first project before selection was restored. Reconcile rows by project ID, update the surviving selected row in place, and preserve a deliberately empty selection. Regression coverage verifies identity, aggregates, and no Reset notification; integration is complete; deferred desktop qualification remains in VS-1894.

- [x] `BUG-18158` `P1` Keep Linux updater handoff qualification portable on Windows CI.
  [Issue #635](https://github.com/ATAC-Helicopter/VaultSync/issues/635).
  The Linux deferred-relaunch test asserted a Unix directory string even when the helper was exercised by the Windows runner, where `Path` correctly normalized it with Windows separators. Derive the expectation through the runtime path API so the cross-platform release gate tests behavior instead of host-specific text. On the exact release head, 115 focused updater tests pass locally and all 919 tests pass on both hosted Windows and Linux; integrated into Stable via #660.

- [x] `VS-1892` `P1` Polish shared pill alignment and theme readability.
  [Issue #631](https://github.com/ATAC-Helicopter/VaultSync/issues/631).
  Center icon-and-label stacks in shared status pills and backup tags. Improve muted text and semantic colors in light and dark themes and check custom-theme muted text against all configured surfaces. Local application build and theme tests pass. Qualify compact density, translated labels, scaling, and screenshots in VS-1894 under the owner-approved exception recorded in VS-1894.

- [x] `VS-1893` `P1` Prepare 1.8.9 release identity and repository tracking.
  [Issue #632](https://github.com/ATAC-Helicopter/VaultSync/issues/632).
  Advance UI, CLI, installer, Store manifest, canonical and public metadata to 1.8.9. Record the published 1.8.8 stable date, target the exact 1.8.8 predecessor, retire the obsolete 1.8.8 working contract, preserve historical evidence, and align roadmap, changelog, What's New, milestone, Project fields, and release documentation. Use release/1.8.9 into Dev, then Stable via merge commits. Validate metadata consumers and release scripts; do not publish or claim qualification during kickoff.

- [x] `VS-1894` `P0` Qualify 1.8.9 desktop continuity and release artifacts.
  [Issue #633](https://github.com/ATAC-Helicopter/VaultSync/issues/633).
  Release gate: verify scroll, expansion, pagination, focus, and selection through deletion, cancellation, background refresh, and empty groups across Windows, macOS, and Linux. Review dark/light/custom themes, compact density, long translations, and 100/150/200 percent scaling; refresh isolated-profile screenshots. Candidate run 35071592180 passes the real released 1.8.8 helper upgrade on Windows x64, Linux x64/ARM64, and macOS Apple Silicon/Intel; Windows installer and both Debian upgrades pass. All platform, patch, and Store packages pass canonical verification and supply-chain proof. The full .NET suite has 919 tests and the script suite has 97 tests. Public draft discovery, interactive UAC/polkit, Wayland/Xorg, packaged Store runtime, and remaining rendered desktop checks are not proven by these tests. Record draft-upload integrity and remaining evidence before promotion; this historical P0 gate was closed on maintainer instruction 2026-09-18, with unproven checks waived for closeout rather than marked passed.

- [x] `VS-1895` `P1` Service coordinated runtime, rendering, and validation dependencies.
  [Issue #636](https://github.com/ATAC-Helicopter/VaultSync/issues/636).
  Update Avalonia to 12.1.2, Dapper to 2.1.86, Microsoft runtime libraries to 10.0.12, and keep every directly pinned SkiaSharp 4.152.0 and HarfBuzzSharp 14.2.1.200 managed/native package aligned across Windows, macOS, Linux, and WebAssembly. Refresh Microsoft.NET.Test.Sdk to 18.10.0 and xUnit analyzers to 2.1.0, and pin CodeQL Action 4.38.0 plus setup-java 6.0.1. Run package-family checks whenever central versions change so partial Dependabot updates fail before merge. Local restore, 919 tests, and the zero-warning build pass; hosted platform checks pass and Stable integration is complete.

- [x] `VS-1896` `P1` Clear remaining desktop Sonar maintainability findings.
  [Issue #637](https://github.com/ATAC-Helicopter/VaultSync/issues/637).
  Make background-task cancellation ownership explicit, capture listener tokens without nullable-field races, split backup-diff tree construction and file classification into focused helpers, consolidate repeated UI keys, simplify project lookup, snapshot labels, summary and activity shaping, backup-row loading, comparison flow, runtime I/O, executable discovery, compact layout, and glass themes, modernize backup-all async repository and destination calls, and document the manual and multi-project coordinator transaction boundaries. The zero-warning build, 919 .NET tests, and 97 script tests pass; hosted analysis is green with 84.5% new-code coverage, and integrated into Stable via #660.

- [x] `BUG-18159` `P0` Prevent page-width bindings from restoring horizontal overflow.
  [Issue #638](https://github.com/ATAC-Helicopter/VaultSync/issues/638).
  Dashboard, Backups, and Settings sized inner content to the outer ScrollViewer viewport and then added page padding, making the desired width exceed the window. Let content measure from the padded available width and reject viewport-width bindings in top-level page scrollers. Local policy tests pass; narrow-window and scaling qualification remains in VS-1894.

- [x] `VS-1897` `P0` Audit and renew 1.8.9 safety, usability, and repository health.
  [Issue #639](https://github.com/ATAC-Helicopter/VaultSync/issues/639).
  Audit correctness, security and edge cases, stale code, UI responsiveness and page purpose, quality-of-life behavior, dependency health, generated-file retention, documentation/localization consistency, and repository hygiene. The first waves remove obsolete placeholder/reflection navigation, an unbound backup activity-chart resize pipeline, and a disconnected automatic destination-import scanner with its dormant coordination state; keep labeled navigation at the default window size, clarify Projects, and record every page's purpose. Fix release-safe findings in focused commits and track architectural or platform-dependent work explicitly. No discovered P0/P1 issue may remain untracked; hosted checks and integration pass; deferred desktop evidence remains in VS-1894.

- [x] `BUG-18160` `P0` Reclaim abandoned metadata read-copy workspaces.
  [Issue #640](https://github.com/ATAC-Helicopter/VaultSync/issues/640).
  Failed or interrupted read-only metadata preview copies could remain under the operating-system temporary root indefinitely. Remove partially created copies immediately, and make startup hygiene prune only stale GUID-owned read-copy directories while preserving recent and unrelated data. Regression coverage passes locally; integrated into Stable via #660.

- [x] `BUG-18161` `P0` Isolate overlapping updater cancellation ownership.
  [Issue #641](https://github.com/ATAC-Helicopter/VaultSync/issues/641).
  A cancelled update check could finish after its replacement started, dispose the replacement's shared cancellation source, and restore macOS log capture too early. Capture each run's source and token, dispose only the owned source, and restore shared logging state only when the completing run still owns the active slot. Local build and regression suites pass; hosted verification passes and Stable integration is complete.

- [x] `BUG-18162` `P0` Restore CLI snapshots from recorded backup data safely.
  [Issue #642](https://github.com/ATAC-Helicopter/VaultSync/issues/642).
  The CLI restore command selected snapshot metadata but copied the current live project tree, and its clean traversal could cross linked paths. Resolve an actual recorded backup, preflight every source and destination before mutation, reject unavailable or unsupported archive/encrypted sources explicitly, and keep cleanup outside project and backup trees. Regression coverage proves restored bytes come from the backup; integrated into Stable via #660.

- [x] `BUG-18163` `P0` Reject empty backup payload paths before cleanup.
  [Issue #643](https://github.com/ATAC-Helicopter/VaultSync/issues/643).
  A malformed or legacy backup row with an empty payload identity could resolve to the complete destination root, allowing restore to read the wrong content or retention to target the root. Reject empty paths in shared backup resolution and retention before any filesystem change. Local regression coverage passes; integrated into Stable via #660.

- [x] `BUG-18164` `P0` Confine CLI preset reads to preset roots.
  [Issue #644](https://github.com/ATAC-Helicopter/VaultSync/issues/644).
  CLI preset names and bundled-index entries could be interpreted as paths outside their intended directories. Accept only names from users and resolve every preset file through shared containment and filesystem-link checks. Cross-platform traversal and contained-file tests pass locally; integrated into Stable via #660.

- [x] `BUG-18165` `P0` Expand only leading home markers in CLI paths.
  [Issue #645](https://github.com/ATAC-Helicopter/VaultSync/issues/645).
  CLI commands replaced every tilde in a path, silently changing valid names such as `folder~copy`, and duplicated the behavior across commands. Expand only a leading home segment through one shared helper and persist resolved database paths. Cross-platform separator and literal-tilde coverage passes locally; integrated into Stable via #660.

- [x] `BUG-18166` `P0` Skip linked directories during backup preflight enumeration.
  [Issue #646](https://github.com/ATAC-Helicopter/VaultSync/issues/646).
  Backup size and file-list preflight used recursive enumeration before per-file containment checks, allowing linked directories to be traversed before their files were rejected. Walk the tree explicitly, skip linked files and directories, and check cancellation between entries. Local build and existing linked-source tests pass; integrated into Stable via #660.

- [x] `BUG-18167` `P0` Parse CLI prune dates invariantly.
  [Issue #647](https://github.com/ATAC-Helicopter/VaultSync/issues/647).
  The destructive `--before` cutoff documented an ISO date but used the machine culture for validation and execution. Require exact invariant `yyyy-MM-dd` input and carry the parsed UTC date into the prune plan. Valid, ambiguous, and impossible-date regression cases pass locally; integrated into Stable via #660.

- [x] `BUG-18168` `P0` Preserve backed snapshots during CLI prune.
  [Issue #648](https://github.com/ATAC-Helicopter/VaultSync/issues/648).
  Snapshot deletion cascades its backup metadata row, but the CLI prune planner previously included snapshots still referenced by stored backups or protected in History. Build one protected-ID set first and apply count/date rules only to eligible snapshots. Mixed-plan regression coverage passes locally; integrated into Stable via #660.

- [x] `BUG-18169` `P0` Verify recorded backup bytes before CLI restore.
  [Issue #649](https://github.com/ATAC-Helicopter/VaultSync/issues/649).
  Folder restore resolved safe recorded paths but did not confirm that their bytes still matched snapshot metadata. Preflight every file size and every available SHA-256 before any cleanup or target write, while retaining size checks for legacy unhashed snapshots. Tamper regression coverage passes locally; integrated into Stable via #660.

- [x] `BUG-18170` `P0` Recover tray refresh after background failures.
  [Issue #650](https://github.com/ATAC-Helicopter/VaultSync/issues/650).
  A tray data-shaping exception occurred before the UI callback that normally released refresh ownership, leaving every later update queued behind a permanently occupied gate. Release ownership after background failures, retain retry throttling and request coalescing, and simplify tray menu construction. The release build and full local suite pass; hosted verification passes and Stable integration is complete.

- [x] `BUG-18171` `P0` Keep Unix instance locks in private app data.
  [Issue #651](https://github.com/ATAC-Helicopter/VaultSync/issues/651).
  Linux and macOS single-instance coordination could use an environment-selected temporary directory. Resolve the default lock beneath absolute per-user application data and fail closed when no private root is available, while retaining explicit test-directory injection. Default-path and cross-process lock tests pass locally; integrated into Stable via #660.

- [x] `BUG-18172` `P0` Support the macOS system rsync in CLI and direct sync.
  [Issue #656](https://github.com/ATAC-Helicopter/VaultSync/issues/656).
  VaultSync passed the redundant `--no-compress` option to every rsync invocation, but the OpenBSD-derived system rsync shipped by macOS rejects that option and aborted real transfers. Leave compression disabled by default without passing the incompatible switch, retain every other safety and transfer argument, and guard the invocation contract with a rejecting test tool. The real isolated macOS CLI self-test now completes snapshot, system-rsync transfer, and full verification; hosted verification passes and Stable integration is complete.

- [x] `BUG-18173` `P0` Reflow dense Backups and Settings cards at compact widths.
  [Issue #657](https://github.com/ATAC-Helicopter/VaultSync/issues/657).
  The Backups summary forced three columns at 900×700, overlapping labels, values, and progress rows even after page-level horizontal scrolling was removed; Settings also kept two unnecessarily narrow columns at 700×700. Reflow Backups to three, two, or one columns from available content width, span its final summary card across the two-column row, and stack Settings content at compact widths. Breakpoint tests, the zero-warning build, and live macOS 900×700 and 700×700 walkthroughs pass without horizontal scrolling or observed overlap; hosted verification passes and Stable integration is complete.

- [x] `BUG-18174` `P0` Include Store uploads in the canonical release contract.
  [Issue #658](https://github.com/ATAC-Helicopter/VaultSync/issues/658).
  Store packages were built separately but omitted from the canonical asset list, which would make strict updater reconciliation reject a release containing the upload. Include enabled Store uploads in canonical generation, verification, SBOMs, and provenance; embed explicit official Store distribution and source-commit metadata. Candidate run 35071592180 passed packaging, canonical verification, SBOMs, provenance, and all five native updater jobs. Draft staging run 35072851550 verified all 20 uploaded files and Store identity/runtime; integrated into Stable via #660.

- [x] `BUG-18175` `P0` Keep VaultSync open for manual archive update media.

  _(Issue #659; implemented on the release branch, Stable integration complete.)_
  Linux tar.gz fallback opens installation files rather than running an installer, but the generic handoff closed VaultSync immediately. Keep the app running for manual Linux archives and macOS disk images, explain the remaining installation/restart steps in all 19 localization files, and retain shutdown for executable installers. Regression tests and all five native candidate updater jobs pass; Stable integration is complete; the interactive permission walkthrough remains in VS-1894.

Maintainer closeout on 2026-09-18: VS-1894 / #633 and milestone 1.8.9 are
complete on explicit instruction after publication. Previously unproven manual
checks are waived for this release closeout, not represented as passed; their
historical limitations remain in the release contract. Applicable 1.9 gates
still require fresh evidence.

---

# VaultSync 1.9 — Recovery Horizon

## Family promise

> Recover from disk and machine-level failure with inspectable evidence and a
> bootable path that does not depend on the installed operating system.

`1.9.0` will not ship disk cloning as an isolated feature. The stable release
requires cloning, validation, image-to-disk recovery, and bootable recovery
media to be ready and tested together.

Recovery Horizon also carries a later **Binary Source Control** track for
binary-heavy project workflows. It is intentionally sequenced after the core
recovery path so it cannot block disk/boot recovery. Its maintained architecture,
storage, locking, recovery, collaboration, and qualification contract is in
[`docs/BINARY_SOURCE_CONTROL_STRATEGY.md`](docs/BINARY_SOURCE_CONTROL_STRATEGY.md).

The maintained strategy, sequencing rationale, architecture gates, Project
entry contract, and `1.10` versus `2.0` decision rule are in
[`docs/RECOVERY_HORIZON_STRATEGY.md`](docs/RECOVERY_HORIZON_STRATEGY.md).

Planning opened on 2026-09-18. The `1.9.0` target remains 2027-03-26; the
family horizon remains 2027-09-24. Later patch milestones define sequence,
not individual committed dates; their Project target dates use the family
horizon until a reviewed patch schedule exists. The conditional VS-1943
follow-up and candidate VS-1971 remain outside the execution kickoff.

## Shared evidence semantics across the 1.9 family — 2026-11-11

The [recovery evidence and semantic limits contract](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md)
clarifies existing VS-1918/1919/1908/1909 qualification, not new immutable
work IDs, public features, cut dates or exceptions to current release gates.
**Recorded**, **payload verified**, **restore/read-back verified**,
**restored OS boot observed**, **application/service checked** and
**failure-independence assessed** are separate claims with bound profile,
method, build, covered bytes, timestamp, outcome and limitations. A claim
cannot be promoted using evidence from another claim.

An image can be byte-identical and still contain application-inconsistent data;
a booted OS can still have unusable services. Arbitrary application semantics
cannot be universally established by generic backup software. Unsupported,
not-run, failed, stale and inconclusive checks stay explicit and do not become
green universal success. Historical 1.8 file-level proofs retain their scope.

Use qualified disposable VM/physical recovery tests for 1.9.0 profiles;
**do not** reinterpret the installed 3 GiB Debian loop as a general supported
Linux profile or public beta. User-configurable recurring drills, opt-in VM
boot tests and narrowly consented application probes are 1.9.5 design work,
not a new blocker for beta.1. Automatic execution of arbitrary recovered
images/scripts is never the default. See the linked contract for threat model,
failure cases, compatibility assumptions and release-by-release ownership.

## 1.9 architecture approval gate

The imported full roadmap and the immutable work-ID crosswalk are recorded in
[the family alignment contract](docs/RELEASE_FAMILY_1.9.md).

Feature implementation does not begin merely because `1.9` is the next release
family. Before destructive disk work or public support claims begin, the
following contracts must be reviewed together:

- the imaging-engine strategy and isolation boundary;
- the versioned image format and incomplete/corrupt-state behavior;
- the supported platform, filesystem, partition, encryption, live-capture,
  Secure Boot, and hardware matrix;
- the security model for compromised sources, credentials, encryption keys,
  recovery media, immutable storage, and provider-account loss;
- portable recovery dependencies and the minimum independent restore path;
- shared identities, dependencies, evidence, and failure domains required by
  later resilience evaluation;
- BSC has its own later architecture gate; it cannot block the preceding
  disk, explorer, portable, offsite, and assurance releases.

Unsupported combinations must remain explicit. A prototype or dependency
spike is evidence for a decision, not a stable product commitment.

## 1.9 CLI rework program

The CLI becomes a first-class power-user interface through the sequenced 1.9 releases. This is a
full command and behavior rework: add missing operations, change inconsistent
semantics where needed, and make terminal use worthwhile for bulk work,
inspection, scripting, unattended verification, and emergency recovery.

- Approve an inventory of commands, user tasks, behavioral defects, and
  compatibility changes before rewriting the command tree.
- Use consistent resource/action commands, stable IDs, explicit selectors,
  predictable configuration precedence, and shared desktop/core services.
- Separate recorded backup creation from live directory mirroring; describe
  the exact data and verification scope used by every restore or check.
- Provide stable structured output, exit codes, stdout/stderr separation,
  non-interactive operation, cancellation, and actionable errors.
- Make destructive operations previewable; generic confirmation must never
  bypass destination identity, containment, overwrite, or integrity checks.
- Add useful bulk/filter workflows, shell completion, contextual examples,
  and packaged CLI discovery on supported systems.
- Preserve supported old commands through explicit aliases or documented
  deprecation and migration; do not silently change existing scripts.
- Introduce image, portable, and offsite commands only alongside the
  corresponding qualified services and supported recovery contracts.

Delivery realigned on 2026-10-03: discovery and legacy-command documentation
in `1.9.1`; independent recovery in `1.9.2`; offsite commands with qualified
services in `1.9.3`; the implemented resource-command, structured-output,
backup/restore and automation rework in `1.9.5`. It is preserved separately
and is not part of the `1.9.0` disk/boot release gate. Existing safety fixes
may be backported independently without introducing the future command tree.

## 1.9 UI migration program

The 1.9 interface is a staged information-architecture migration, not a
single-release visual rewrite. Existing workflows remain available until their
replacement is complete, keyboard-accessible, localized, and proven against
the same underlying operations.

Migration principles:

- organize around user intent: `Protect`, `History`, `Recover`, and `Manage`;
- separate routine status and next actions from expert configuration;
- keep one authoritative route/state model instead of page-specific navigation
  flags and reflection-based fallbacks;
- preserve deep links, selected project, filters, and unfinished work when
  navigating;
- migrate one workflow family at a time behind stable service contracts;
- remove the legacy shell only after parity and usability qualification;
- treat themes as presentation over shared semantic resources, not separate
  layouts;
- do not use hidden telemetry to judge the redesign; rely on explicit
  usability sessions, opt-in feedback, and local diagnostics.

## Existing 1.9 foundation IDs

- [ ] `VS-1902` `P1` Add trusted application signing where operationally and
  financially feasible. _(Tracked by #113.)_
  - 2026-10-13: mandatory keyless provenance covers canonical manifests and all
    updater assets with workflow/ref/commit-bound online and offline checks.
    Proof is retained and reverified before draft upload. Native publisher
    certificates remain unavailable; unsigned metadata stays truthful.
    Historical 1.8.9 signing was independently verified, including tamper
    rejection. New-run and platform upgrade qualification remain open.
    See [signing policy](docs/RELEASE_SIGNING.md); Refs #113 in #736.
  - 2026-10-20: beta packaging and signing share an explicit 1.9.0 preparation-ref
    authorization without moving Dev or merging #736. Qualified disk evidence,
    actual source SHA/ref and canonical identity checks remain mandatory.
    Beta draft staging, immutable tag routing and exact installed upgrades remain open.
  - 2026-10-21: draft assembly now accepts an exact successful preparation-head
    beta run, rechecks actual-ref signatures and an existing tag at that source,
    and uploads only missing matching assets to an existing Dev-marked private
    prerelease. All direct packages are required; Store is excluded and patch
    pairs follow explicit inputs. Stable retains its full 19-asset matrix.
    Live beta/tag/API behavior and installed 1.8.9 upgrades remain unqualified.
    See [draft assembly evidence](docs/release-evidence/1.9-beta-draft-2026-10-21.md).
- [x] `VS-1903` `P2` Add background integrity audits with alerts.
  - Scope: retain the delivered background repository-integrity audit and its
    user-visible warning path as historical foundation work.
  - Acceptance: issue #114 remains closed and Done; any later scheduling,
    evidence, or recovery-assurance expansion receives a new release-specific
    identifier rather than reopening or reusing `VS-1903`.

## 1.9 Binary Source Control architecture gate

Binary Source Control is a separate version-control repository model, not a
rename of backup snapshots and not a Git replacement. Implementation may use
prototypes and benchmarks before this gate closes, but stable-format work does
not begin until the following contracts are approved together:

- [ ] `VS-1981` `P0` Define the Binary Source Control architecture,
  repository format, immutable object/change graph, product boundary, backend
  primitives, threat model, migration rules, and Stable-versus-Preview gate.
  _(Issue #703.)_
- [ ] `VS-1982` `P0` Define BSC authorship, workspace identity, ownership,
  long-lived path locks, short writer leases, guarded ref updates, stale-lock
  takeover, conflict review, and audit evidence.
  _(Issue #704.)_

The gate must explicitly preserve the distinction from `VS-1801` full
`.git` repository backup. BSC must coexist with Git without silently mutating
Git metadata or claiming Git LFS protocol compatibility.

The full maintained strategy is
[`docs/BINARY_SOURCE_CONTROL_STRATEGY.md`](docs/BINARY_SOURCE_CONTROL_STRATEGY.md).

## 1.9.0 — Disk and Bootable Recovery Foundation

**Evidence clarification (no expansion of beta.1 scope):** VS-1908/1909 and
VS-1918/1919 must record separate capture-integrity, independent target
read-back and restored-OS boot results for each explicitly advertised profile.
The actual 2026-11-10 Debian VM pass is limited to its recorded fixture;
application/configuration continuity, physical hardware qualification,
media/capacity/interruption work and shared release gates remain open.
Boot does not promise arbitrary database or application consistency.
[Scope and test contract](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


**Status:** Active implementation; worker, independent recovery and qualification gates remain open
**Planning started:** 2026-09-18
**Current stable:** `1.8.10`, published 2026-11-15
**Stable target:** 2027-03-26
**Working branch:** `work/1.9-roadmap-realignment` (sole release PR #736)
**Protected release identity:** `release/1.9.0`
**Stable integration target:** `Stable`
**Installed upgrade and rollback predecessor:** Published `1.8.11`
**Release contract:** [1.9.0 kickoff and gates](docs/RELEASE_1.9.0.md)
**Tagline:** *Recover when the installed system cannot.*

The maintainer's 2026-11-05 [staged disk beta program](docs/BETA_PROGRAM_1.9.0.md)
keeps Windows, macOS and Linux desktop support in every beta. Only cloning and
recovery scope is staged: beta 1 Linux, beta 2 adds Windows, beta 3 adds macOS.
Each advertised profile requires an independently qualified complete disk loop
and destructive-refusal tests. Final 1.9.0 scope and shared release gates remain;
physical hardware breadth stays a stable gate. Later 1.9.x features retain their
owning releases.

Updater owner-transfer compatibility from [PR #721](https://github.com/ATAC-Helicopter/VaultSync/pull/721)
is staged for this release through [PR #722](https://github.com/ATAC-Helicopter/VaultSync/pull/722).
The unpublished 1.9.0 desktop candidate passed installed upgrade and rollback
from 1.8.11 on Windows x64, macOS Intel and Apple Silicon, and Debian x64 and
ARM64. The repository must not transfer before a compatible release is adopted.
[Candidate package receipts](https://github.com/ATAC-Helicopter/VaultSync/actions/runs/53036089336).

Installed-loop checkpoint (2026-11-10): source7ac4 completes product capture,
export, graphical restore, full byte comparison and source-absent restored UEFI/
light-X11 boot on the disposable3GiB Linux fixture. Durable final cleanup passes.
[Evidence](docs/release-evidence/1.9-installed-linux-os-loop-2026-11-10.json).
Black partial redraws, capacity/media/fault and shared beta gates remain open;
no support profile is promoted.

- [ ] `BUG-19053` `P2` Keep recovery and language controls accessible during guided setup. Issue #872.
    - Integrated PR #885 into the release preparation branch. The floating guide starts with language selection and introduces disk recovery after the project recovery drill.
- [ ] `BUG-19056` `P1` Keep ZIP staging outside the system temporary filesystem. Issue #877.
- [ ] `BUG-19057` `P2` Investigate the Beta 1 UI watchdog reports on macOS ARM64. Issue #878.
- [ ] `BUG-19058` `P2` Restore tray icon registration on Windows and Linux. Issue #886.
- [ ] `BUG-19062` `P2` Investigate tray idle CPU and memory on Linux. Issue #938.
    - Stop hidden destination animations, defer desktop pages until first use and reduce diagnostic wakeups in the tray. Verify the remaining reported CPU and memory behavior on the installed Wayland AppImage.
- [ ] `BUG-19065` `P0` Size the offline disk inspection deadline for large images. Issue #950.
- [ ] `BUG-19064` `P0` Wait for kernel graphics initialization before opening offline restoration. Issue #948.
- [ ] `BUG-19063` `P1` Prevent exclusion matching timeouts during snapshot scans. Issue #943.
    - Preserve existing ignore matching semantics and qualify the fix through snapshot creation on the release candidate.
- [ ] `BUG-19055` `P1` Verify stored ZIP payloads against their own snapshot after backup. Issue #876.
- [ ] `BUG-19054` `P2` Render each Guide step once across navigation and language changes. Issue #873.
- [ ] `BUG-19046` `P0` Avoid duplicate payload scans during offline image verification.
  - Fixed reader2495c59 now verifies the same3GiB in73.807s with24583reads,
    worker exit0, full verified bytes and digest. No timeout increase, source/
    target attachment or repository mutation; guest staging removed and VM
    stopped. Full installed capture/export/restore/boot remains unqualified.
  - The read-only d42 probe passes its verified64KiB baseline, then exits124
    after121.58s and5,145,659,540 broker bytes on a sealed3GiB image.
    Remove redundant complete rereads while preserving computed digest,
    manifest/GPT integrity and cancellation. Native retest and larger-image
    work-budget qualification remain open; issue #831, PR #736.
- [ ] `BUG-19045` `P0` Observe recovery image refresh tasks and explicit cancellation.
  - Image-list refresh now returns an observed task and the refresh button keeps
    the active image-choice cancellation token. Twenty-four focused warning-as-error
    Release presentation cases pass, including cancellation and late refresh failures.
    No Core/device/protocol change or new UI text; native rendering and hosted
    Sonar confirmation remain open. Issue #828; PR #736; not release-qualified.
- [ ] `BUG-19044` `P0` Keep recovery wizard content visible during software redraws.
  - November10: retained frames still fail in the full OS loop. A scoped Skia
    root-clip layer candidate builds cleanly; native redraw proof remains pending.
  - Native source 1f6644b accepts image-folder input and reaches destination
    selection, but content can turn black on updates. A retained software-buffer
    candidate preserves existing CPU pixels. Source caa8ebf renders complete folder
    and final windows; a fresh sequenced run verifies destination selection,
    Cancel/refusal and Close cleanup without writes. Full media/profile and
    physical-handoff qualification remain open. Issue #827; PR #736.
- [ ] `BUG-19043` `P0` Restore keyboard focus in the isolated graphical recovery controller.
  - Follow-up (2026-11-05): the pinned framework exposes native windows as XID;
    the original candidate rejected that descriptor. Eighteen focused cases now
    cover valid native bounds, foreign/reserved/null handles and keyboard input.
    The corrected candidate still requires installed X11 interaction proof.
  - The fa0fea0 offline probe renders the actual wizard and terminal screen, but
    input remains unqualified without a window manager. A narrow controller-local
    candidate requests focus on its own mapped X11 window once at startup and
    preserves independent VT1 authorization. Native keyboard/cancel/cleanup evidence remains required.
    Issue #826; preparation PR #736; not release-qualified.
- [ ] `VS-1910` `P0` Define the 1.9 information architecture, route model,
  workflow boundaries, navigation invariants, and legacy-shell migration map.
  - The desktop Recovery page links to Disk Cloning, which guides offline
    preparation and restore while keeping desktop image verification read-only.
  - User journey clarification (2026-11-06): distinguish the delivered read-only
    desktop panel and laboratory recovery entry from product image/media creation,
    desktop-to-recovery restart and post-restore application/identity reconciliation.
    See [the user journey](docs/RECOVERY_USER_JOURNEY_1.9.md); none of those open
    capabilities is qualified by a visible wizard.
  - Direction (2026-11-04): a dedicated Disk Cloning desktop page separates
    disk images from project Recovery, retaining cached selection and typed
    navigation on Windows/macOS/Linux. Page visibility does not qualify the
    Linux-only verifier or deliver all-platform capture/restore; see the
    [disk workflow boundary](docs/ROUTE_ARCHITECTURE_1.9.md#dedicated-disk-workflow--2026-11-04).
  - Progress: the [route architecture review draft](docs/ROUTE_ARCHITECTURE_1.9.md)
    inventories the current shell and proposes typed routes, state ownership,
    compatibility mapping, and parity gates. The October 9 in-memory coordinator
    prototype adds bounded back/forward history and resolve-before-commit navigation,
    including cancellation and overlapping-request regression coverage.
    The subsequent page-shell integration adds localized Back/Forward controls
    and Alt+Left/Right, ordered/coalesced last-page writes, synchronous startup
    restoration and retention of unfinished History drafts on same-snapshot refresh.
    Native Linux UI evidence and limitations are recorded in the
    [navigation ledger](docs/release-evidence/1.9-navigation-2026-10-09.md).
    The [October 9 public diary](https://fglabs.dev/devlog/vaultsync-190-keeping-your-place) documents this increment with actual screenshots; Reddit text awaits maintainer submission.
    API, deep-link inventory, and
    cross-platform usability evidence remain open. _(Issue #501.)_
- [ ] `VS-1917` `P0` Define the versioned disk-image format and compatibility
  contract.
  - Progress: the [format review draft](docs/DISK_IMAGE_FORMAT_1.9.md) defines
    coverage, integrity, completion/checkpoints, read-only compatibility and
    permanent fixture requirements. A bounded logical-map prototype now checks
    exact coverage, raw part bounds, zero reconstruction and incomplete states;
    a complete structure remains unverified. A bounded read-only draft envelope
    recognizer, permanent header/refusal fixtures and streaming raw-part digest
    checks now exist. A bounded draft manifest/completion reader now binds image
    identity, generation, extent map and raw payload digests. Draft schema 2 now
    binds regular-file source/tool claims and GPT layout observations, with
    copied-layout checks before completion and after reconstruction. Native source
    observations and complete-image qualification remain open; joint direction was approved on October 20. See the
    [payload verification evidence](docs/release-evidence/1.9-payload-verification-2026-10-13.md).
    See also [manifest binding evidence](docs/release-evidence/1.9-manifest-binding-2026-10-13.md).
  - Raw reader increment (2026-10-20): frozen first-profile bytes distinguish
    fixture and offline-block source claims; strict capacity/total metadata/GPT
    limits and actual payload layout comparison now complement content hashes.
    Permanent independent valid/refusal cases cover both sector geometries.
    The pure bounded encoder reproduces those bytes exactly, rejecting invalid
    identity, origin, geometry, partition and digest claims before serialization.
    Encoding supplies no durable completion or native acquisition.
    This opens no devices and proves no durable capture, source trust or restore.
    See [wire contract](docs/DISK_IMAGE_RAW_WIRE_1.9.md) and
    [current evidence](docs/release-evidence/1.9-raw-image-reader-2026-10-20.md).
  - GPT increment (2026-10-15): bounded read-only inspection validates protective
    MBR, primary/backup header and array CRCs, GUIDs and partition ranges. Both
    geometry fixtures survive capture/reconstruction with identical layout roots;
    colliding array CRCs still require exact copy equality. This adds no device
    adapter or stable serialization. See [GPT evidence](docs/release-evidence/1.9-gpt-inspection-2026-10-15.md).
  - Origin increment (2026-10-15): explicit GPT-file captures retain source and
    observation IDs, UTC time, physical geometry, full partition observations and
    tool version/source commit. Layout changes prevent completion; reconstructed
    bytes must match the recorded layout. Generic verification reports claims,
    not authenticated origin. Legacy schema 1 remains readable. See
    [origin evidence](docs/release-evidence/1.9-image-origin-2026-10-15.md).
  - Scope: cover source identity, partition layout, block/sparse maps,
    integrity records, compression and encryption descriptors, incomplete and
    resumable states, build identity, and reader/writer compatibility.
  - Acceptance: incomplete images cannot appear valid; verification detects
    missing or corrupt regions; readers reject unsupported versions without
    mutation. _(Issue #574.)_
- [ ] `BUG-19026` `P0` Reject unaligned raw payload offsets.
  - Progress: stored extent offsets now require logical-sector alignment even
    when their byte ranges fit within a payload. Regression cases cover 512/4096
    sectors and refuse before payload reads. Issue #780; preparation PR #736.
  - Acceptance: current-head checks pass and only aligned raw maps can be verified;
    destructive restore and disk qualification remain gated.
- [ ] `BUG-19027` `P1` Read the exclusion preset catalog consistently.
  - Progress: UI, CLI and backup readers now accept the shipped lowercase JSON
    fields and legacy PascalCase catalogs. An end-to-end regression resolves
    `cpp` to `c_cpp.vaultsyncignore`, displays its ID and excludes generated files.
    Issue #781; preparation PR #736.
  - Acceptance: catalog selection and applied rules agree on the actual head;
    recovery/upgrade and release gates remain separate.
- [ ] `BUG-19028` `P1` Exclude saved Unity profiler captures from source backups.
  - Progress: read-only inspection of three maintainer-selected Unity archives
    found two `.pdata` files contributing approximately 98 percent of logical
    backup bytes. The Unity preset now excludes that diagnostic capture format;
    source, normal assets, project settings and package manifests/locks remain
    covered by regression fixtures. Issue #782; preparation PR #736.
  - Acceptance: current-head checks and native exclusion comparison pass; existing
    archives remain preserved. See [preset audit evidence](docs/release-evidence/1.9-exclusion-presets-2026-10-13.md).
- [ ] `BUG-19030` `P1` Localize omitted desktop messages and enforce UI coverage.
  - 2026-10-13: missing keys, initial Guide/Recovery text, coverage units,
    Recovery summaries and updater outcomes use all 19 locale catalogs.
    Cached Guide/Recovery text reapplies on language changes without resetting
    filters/search or rewriting recorded evidence. Structural/source checks run
    in local validation, required CI and before packaging. Issue #785; Refs #785
    in #736. See [localization contract](docs/LOCALIZATION.md).
- [ ] `BUG-19029` `P1` Unmount the actual SMB share root for nested destinations.
  - Progress: the preset audit reproduced auto-unmount targeting a share's `Dev`
    child instead of the mount point. Cleanup now resolves the current SMB mount
    root with path-boundary checks and chooses the most specific matching mount.
    Issue #783; preparation PR #736.
  - Acceptance: nested/root/neighbor/parent-traversal regressions pass and temporary
    audit mounts close without modifying stored backups.
- [ ] `VS-1918` `P0` Approve the imaging-engine strategy and supported-system
  matrix before implementation claims begin.
  - 2026-11-05: stage disk qualification by OS while preserving all desktop
    targets; see the [beta program](docs/BETA_PROGRAM_1.9.0.md). Production
    capture integration, image access and a real Linux OS loop remain open.
  - Joint review package (2026-10-20): concrete offline platform/raw format,
    bounds, completion, privilege, target identity and desktop recommendations
    are ready in [the combined review](docs/ARCHITECTURE_REVIEW_1.9.0.md).
    The maintainer explicitly approved that package after review; the matrix
    retains the named, dated and hash-bound decision. All profiles stay candidates.
  - Progress: [ADR 001](docs/adr/001-imaging-engine-1.9.md) compares engines and
    proposes an isolated full raw/offline profile. Four candidate GPT/UEFI
    ext4/NTFS sector profiles have an executable evidence gate; none is qualified.
    The October 5 gate fix rejects runs preceding valid retained engine approval.
    Joint direction approval is now recorded; concrete privilege/format security
    implementation and actual recovery runs remain open.
    October 9 CI follow-up enforces a runtime-independent 64-container JSON
    depth bound, including escaped-string and boundary regressions; see the
    [CI repair evidence](docs/release-evidence/1.9-json-depth-2026-10-09.md).
  - Lab preflight (2026-10-15): a pinned Debian guest boots x86 UEFI/ext4/512
    under isolated QEMU with no network/host devices, emits observation markers
    and powers off. Core also inspects the real 3 GiB GPT after conversion.
    Cloud network-wait/SSH failures are retained; this is not recovery media,
    engine approval or disk qualification. See [lab evidence](docs/release-evidence/1.9-vm-lab-preflight-2026-10-15.md).
  - Scope: decide build versus integration, privilege and isolation boundaries,
    supported operating systems, filesystems, partition tables, encryption,
    live capture, Secure Boot, recovery-media signing, drivers, and hardware.
  - Acceptance: every supported combination has a qualification method and
    every unsupported combination has explicit product and documentation
    behavior. _(Issue #575.)_
- [ ] `VS-1919` `P0` Define recovery identities, dependencies, failure domains,
  and evidence provenance shared by Recovery Horizon and candidate Resilience.
  - Progress: the [identity/evidence review draft](docs/RECOVERY_IDENTITIES_1.9.md)
    defines generation binding, dependency alternatives, failure correlation,
    evidence provenance/freshness and privacy. The October 9 single-observation
    prototype tests binding, chronology, basis and outcome separately, and fixes
    future timestamps in existing confidence evaluation. The October 12 read-only
    dependency prototype checks required groups, explicit alternatives, missing
    parents, cycles and graph limits with synthetic observations. A subsequent
    generation-bound failure-domain simulation distinguishes modeled coverage
    loss, retained alternatives and unknown correlation while preserving measured
    baseline observations. Stable schemas, conflict selection, domain membership
    provenance and joint architecture approval
    remain open; see [dependency evidence](docs/release-evidence/1.9-dependencies-2026-10-12.md).
    A subsequent contract batch combines up to 32 modeled failures and refuses
    ambiguous current observations without guessing precedence. See
    [batch validation](docs/release-evidence/1.9-contract-batch-2026-10-12.md).
  - Scope: model devices, sites, repositories, destinations, credentials,
    encryption-key references, recovery media, tools, recovery points,
    verification, drills, and dependency correlation without exporting secrets.
  - Acceptance: later readiness and scenario evaluation can distinguish
    recorded facts, measured evidence, simulation, inference, user confirmation,
    stale evidence, missing evidence, and unsupported checks. _(Issue #576.)_
- [ ] `BUG-19033` `P1` Preserve canonical priority when adopting existing issues.
  - Scope: default adoption uses the roadmap or existing priority and removes
    conflicting priority labels atomically without changing unrelated labels.
    Unknown conflicts or denied metadata writes cannot report adoption success.
  - Progress (2026-10-15): #792 supplies the sole defect owner; regressions
    cover P0/P1 preservation, explicit overrides and failed writes. Shared
    contributor tooling applies to all preparation heads; release gates stay open.
- [ ] `BUG-19032` `P1` Keep destination totals independent of partial backup lists.
  - Scope: count complete recorded history off the UI thread, retaining light
    page caches and describing known logical size honestly in all locales.
  - Progress: a narrow accounting projection feeds sidebar totals and quota
    suggestions separately from five-item page caches. Partial/empty page loads
    cannot replace those totals. Cached labels reapply on language changes.
    Issue #790; preparation PR #736. See [current evidence](docs/release-evidence/1.9-destination-sidebar-2026-10-14.md).
  - Acceptance: current-head Release and localization checks pass; native sidebar
    review and cross-device checks distinguish database coverage from actual
    allocated destination storage. Release acceptance remains open.
- [ ] `BUG-19031` `P2` Bound synthetic capture and reconstruction before payload storage.
  - Follow-up (2026-10-15): reconstruction enforces its capacity limit during
    metadata parsing, before payload reads or staging writes. Both oversized raw
    regressions failed before correction; exact-limit cases retain truncation
    refusal. Empty temporary workspaces can remain for diagnostics. See
    [reconstruction admission evidence](docs/release-evidence/1.9-reconstruction-limit-2026-10-15.md).
  - Progress: requests above 1 GiB are refused before source reads or workspace
    creation, matching the reconstruction fixture limit. Boundary regressions
    cover 512/4096-byte sectors without allocating large files. Issue #789;
    preparation PR #736. See [capture limit evidence](docs/release-evidence/1.9-capture-limit-2026-10-14.md).
  - Scope: apply the reconstruction fixture's resource bound to synthetic capture;
    keep disk support and device authorization outside this correction.
  - Acceptance: current-head Release checks pass, oversized requests allocate no
    workspace and supported boundaries retain truncation refusal. This fixture
    correction does not qualify disk capture or recovery.
- [ ] `VS-1904` `P0` Build an isolated disk/partition cloning engine with
  - Admission refusal coverage (2026-11-08): add an isolated Linux readonly
    closure fixture and capture monitor/no-selection lifecycle regressions.
    Twelve focused Release host tests pass; native fixture execution and its
    coverage import remain pending CI. No admitted lease, media or profile
    qualification is inferred from negative cases; Refs #492 in #736.
  - Readback diagnosis (2026-11-06): the installed37d7 probe copied3GiB, then
    refused after sealing without publishing an image or changing the target.
    Bounded local phase/outcome/elapsed/read counters now separate inspection
    failures without altering verification, deadlines or publication barriers.
    Native diagnosis and the restored-OS loop remain open; Refs #492 in #736.
  - Recovery copy follow-up (2026-11-06): fixed-path verified copies preserve
    private originals and separate publication uncertainty.81 focused Release
    cases, ten producer tests and host build pass; actual controller access,
    native capture/export and the complete OS loop remain unqualified.
  - 2026-11-06: installed offline console capture selects an exact fresh source
    and rejects same/unknown output ancestry before allocation.194 focused
    Release cases, nine staging tests and host build pass; native execution,
    safe image export/access and complete Linux recovery remain open. See
    [capture contract](docs/RECOVERY_CAPTURE_1.9.md); Refs #492 in #736.
  explicit operation states and checkpoint contracts.
  - Requirement (2026-11-04): the maintainer requests operational cloning on
    every supported desktop OS. Current Linux/ext4 and Windows/NTFS offline
    candidates do not cover macOS/APFS. Resolve that platform gap with VS-1918
    before claiming parity; preserve exclusions and require measured recovery.
    A cross-platform navigation entry alone does not complete this requirement.
  - Progress: a file-only capture prototype streams synthetic input into an
    exclusive temporary workspace, flushes the payload before manifest/completion
    publication and preserves incomplete/interrupted/failed captures. Independent
    encoded fixtures and read-back verification pass; device adapters, source
    consistency, privileged worker isolation, checkpoints/resume and crash/filesystem durability
    remain open. See [file capture evidence](docs/release-evidence/1.9-file-capture-2026-10-13.md).
    A separate read-only inventory executable now accepts one bounded, correlated
    request over inherited pipes, with refusal before observation and a host
    deadline. A fixed-path parent client now enforces correlated bounded replies,
    strict JSON, process exit, timeout/cancellation and cleanup. It is not an
    authenticated/elevated worker or desktop integration.
    A same-privilege Linux x64 adapter now opens read descriptors with exclusive
    claims and binds native type, device number, disk sequence and geometry.
    Every read rechecks the held descriptor; real virtual-device tests cover
    mounted/busy/changed refusals and hot removal. This is not an offline or
    complete-capture guarantee.
    A same-privilege raw capture pipeline now requires a kernel-read-only source,
    reserves private ext4 output, copies and verifies all bytes/GPT, flushes files
    and directories, then publishes with rename-no-replace. Interruptions stay
    partial; unconfirmed parent-sync outcomes cannot report completed images.
    Authenticated worker/UI/media, source consistency, recovery and power-failure
    qualification remain open. See [capture contract](docs/LINUX_RAW_CAPTURE_1.9.md).
    Issue #492; preparation PR #736. See
    [worker contract](docs/DISK_WORKER_1.9.md) and
    [worker evidence](docs/release-evidence/1.9-disk-worker-2026-10-17.md),
    [parent client](docs/release-evidence/1.9-disk-worker-client-2026-10-20.md) and
    [native reads](docs/release-evidence/1.9-linux-block-read-2026-10-20.md).
  - Kernel peer increment (2026-10-21): an internal Linux x64 Unix-stream
    binding checks expected connect-time PID/UID/GID and holds SO_PEERPIDFD,
    never reopening a numeric PID. Unsupported options, disconnect, mismatch,
    exit and failed rechecks refuse/release the lease; the caller owns the
    socket. Native child/fork tests prove dead peers invalidate even while an
    inherited socket remains open. This is not build trust, per-message origin,
    privilege or operation consent; integration and sandboxing remain open.
    See [peer evidence](docs/release-evidence/1.9-worker-peer-2026-10-21.md).
  - Inventory integration (2026-10-21): Linux x64 launchers now require a private
    same-privilege peer rendezvous, matching the actual child and kernel parent
    PID/UID/GID before any request. A completion acknowledgement keeps the child
    alive through bounded response validation; EOF, empty stderr and exit zero
    remain mandatory. Unsupported binding refuses without a pipe-only fallback.
    This is read-only inventory, not publisher trust, sandboxing, elevation,
    per-message authentication or device-operation authority. See the
    [integration contract](docs/DISK_WORKER_1.9.md#inventory-peer-integration--2026-10-21).
  - Exclusive restore acquisition (2026-10-22): an internal Linux x64 opener
    binds sealed image facts, fresh exact target/boot/namespace observations and
    original/staging/journal ancestry before and after openat2 O_RDWR/O_EXCL.
    File/link substitutes, competing claims, changed identity/topology, disposed
    stages and mismatched/started journals refuse without writes. Final native
    run: 59 cases across 512/4096-byte fixtures; required Release: 1,955 Core /
    261 Python. This grants no consent/offline authority and has no worker/UI
    route. Hosted feedback also simplifies ownership flow and native marshalling
    without changing admission, syscall flags or write ordering. See
    [contract](docs/LINUX_RAW_RESTORE_OPEN_1.9.md) and
    [current evidence](docs/release-evidence/1.9-restore-open-2026-10-22.md).
  - Isolated reader increment (2026-10-22): a separate Linux x64 worker now reads
    only bounded ranges of two caller-held streams, with fixed binary facts and
    an independent whole-payload SHA-256. Trusted bootstrap precedes privilege
    reduction and a syscall allowlist synchronized across all threads. The parent
    requires complete stable kernel credential/filter observations, terminal ACK,
    EOF, empty diagnostics and exit zero. No file/device path or writable operation
    crosses the inspection protocol. The subsequent VS-1907 increment now requires
    reader-first staging and byte-only writer checks; trusted build/role, offline
    consent and media/UI remain open.
    See [reader contract](docs/IMAGE_INSPECTION_WORKER_1.9.md) and
    [source-bound evidence](docs/release-evidence/1.9-image-inspection-2026-10-22.md).
  - Capture inspection integration (2026-10-23): source GPT is parsed in the
    restricted reader before output allocation and after copying. Capture files
    are sealed/reopened read-only before mandatory isolated image verification;
    exact byte hashes bind metadata/payload without parent-side image/GPT parsing.
    The bounded flat GPT protocol carries no paths, names or device authority.
    Missing/failing readers never trigger a parser fallback. Native/Release checks
    and remaining acceptance are recorded in
    [source-bound evidence](docs/release-evidence/1.9-capture-inspection-2026-10-23.md).
    Installed build/role/authority, media/UI, complete recovery and release gates
    remain open; no candidate profile is promoted.
  - Local worker installation (2026-10-25): Linux x64 packaging now stages a
    bounded self-contained read-only closure. Explicit Core target negotiation and
    real Linux CI staging enforce matching UI/helper builds. Public clients check file hashes,
    ownership, permissions, exact Core/source/role and the authenticated child's
    executable before sending requests; changed installations refuse. This grants
    neither publisher trust nor writable authority. See the
    [installation contract](docs/DISK_WORKER_1.9.md#local-installation-integrity-and-packaging--2026-10-25)
    and [current evidence](docs/release-evidence/1.9-worker-installation-2026-10-25.md).
    Offline/device consent, writable lifetime, media/UI, recovery and package
    qualification remain open; no profile is promoted.
- [ ] `BUG-19042` `P2` Keep automatic destination metadata imports periodic after startup.
  - Read-copy follow-up (2026-10-28): preview and no-source-write imports
    require stable DB/WAL/journal copies, omit SHM and refuse partial copying or
    source changes. Owned Unix workspaces are private; observed-length streaming
    is bounded. Thirty directly relevant cases pass; unrelated suites skipped.
    An earlier hosted count failure is not attributed to this confirmed copy
    weakness; added diagnostics preserve all safety assertions. S8949 tasks
    explicitly retain CancellationToken.None rather than an unrelated updater
    cancellation token. No suppression or beta qualification is claimed.
  - Owner #824; preparation PR #736. The existing five-minute timer checks
    opted-in active accessible destinations independently of optional daily
    maintenance. Preserve read-only import, unchanged-source cache, throttle,
    retry and single-flight behavior; no path creation, new mounts or backup
    retention/deletion in this automatic pass. Private read copies prevent source
    SQLite sidecar writes; passive mount resolution suppresses keepalive writers.
    Fifteen focused cases pass, including unchanged-source and passive-probe
    regressions; unrelated suites/builds were skipped. No whole-app/preset
    configuration sync is added.
    In progress, started 2026-10-28; native macOS validation remains separate.
- [ ] `BUG-19041` `P2` Restore preset editor icons across operating systems.
  - Owner #823; preparation PR #736. Replace the Windows-font edit glyph with
    an Avalonia vector, preserving translated text, command and visibility.
    Diff/resource inspection only: no new behavior, strings or dependencies;
    unrelated suites/builds deliberately skipped. Native rendering remains
    distinct from static evidence. In progress, started 2026-10-28.
- [ ] `BUG-19040` `P1` Allow native GUI registration in isolated macOS QA packages.
  - Signing follow-up (2026-10-26): fixed absolute-tool/literal-argument calls
    derive the validated QA identity from Info.plist. Native minimal-bundle
    signing and strict verification pass; its scratch bundle is removed.
    This is not a new GUI or release qualification. Hosted S8705 reanalysis
    remains required on the next pushed head.
  - Owner #819; preparation PR #736. Both automatic and manual QA launches abort
    because the sandbox denies the precise Launch Services lookup required by
    Avalonia. Preserve private containers and network denial; add only the named
    service permission and a create-only, self-contained QA package builder.
  - Acceptance: reproduce the sandbox denial, verify native launch/onboarding
    and Recovery rendering from the generated package, protect isolation and
    existing artifacts, pass Release/contracts and exact-head hosted checks.
    The [QA contract](docs/MACOS_QA_VALIDATION.md) records the actual root cause
    and corrects the earlier connection-failure attribution. This does not
    qualify disk support, updater behavior or publisher signing. In progress,
    started 2026-10-26; no release or profile is promoted.
- [ ] `BUG-19039` `P0` Avoid small remote reads during full-image digest verification.
  - Owner #816; preparation PR #736. A 3 GiB offline OS capture copied all bytes
    but refused final verification. The second digest used 4 KiB authenticated
    exchanges; an independent 2 MiB probe measured 512 calls versus 16 bounded
    128 KiB calls with identical SHA-256. Reuse exact-length bounded hashing in
    the worker and trusted warmup; preserve protocol budgets and deadlines.
  - Acceptance: request-count/corruption/cancellation regressions, actual full OS
    capture/restore/boot evidence and required Release/exact-head checks.
    Current backend loop passes; [measurements and limits](docs/release-evidence/1.9-owned-restore-2026-10-26.md)
    keep product qualification separate.
    In progress, started 2026-10-25; no support profile is qualified by this fix.
- [ ] `BUG-19038` `P0` Confine Linux worker staging to trusted build directories.
  - Owner #815; preparation PR #736. Canonicalized input and output directories
    must remain within the repository, system temporary root or runner temporary
    root. Refuse traversal aliases, symlinks escaping those roots and filesystem
    root as an allowed boundary before worker execution or output mutation.
  - Acceptance: path refusal regressions, required Release and exact-head Sonar
    security gate; preserve existing outputs and final release/package gates.
    In progress, started 2026-10-25; no release qualification or Completed date.
- [ ] `VS-1999` `P1` Manage and qualify multiple project roots. Issue #939.
    - Review PR #935 and its Linux source identity follow-ups #936 and #937. Retain the mounted-source evidence and qualify the integrated candidate before promotion.
- [x] `VS-1995` `P1` Show imported file-backup projects in Projects with origin labels. Issue #784.
  - Progress: imported projects remain visible without source paths. A local
    persisted import marker distinguishes origin from restore state; cards,
    compact rows and details display a translated label and source availability.
    Discovery merges restored paths without replacing the registered project name.
    Imported-only historical entries with missing sources can recover the marker.
    Issue #784; preparation PR #736.
  - Acceptance: additive schema/import/restore/discovery regressions and focused
    UI checks pass; origin labels do not authorize backup or disk restore.
- [ ] `VS-1998` `P1` Add private technical diagnostics with beta-only default delivery.
  - Scope: allowlisted operation/error/build data, bounded local records, beta-only
    default policy with isolated preferences and queues, explicit non-beta opt-in,
    cancellable upload queue, private FG Labs reception,
    grouped operator alerts and daily summaries. Never upload existing logs,
    user content, paths, identities, credentials or free-form exception messages.
  - Acceptance: prove consent/revocation, hostile input, retry/deduplication,
    retention and authenticated review across the application and receiver;
    translate every application control and document provider configuration.
    Issue #805; sole preparation PR #736; receiver fglabs-site#49.
    October 19 local validation passed, including actual desktop failure/hang
    receipt; deployed synthetic hang delivery also reached the operator inbox.
    Exact source evidence and remaining release gates are recorded in
    docs/release-evidence/1.9-product-diagnostics-2026-10-19.md.
    October 20 expands beta operation starts/durations/cancellations/failures,
    startup/shutdown and sparse UI responsiveness/recovery. Error-priority
    retention stays bounded; policy 2 is beta-only on both client and receiver.
    Native Italian disclosure/default sending/disable are observed in isolation.
    See [current policy evidence](docs/release-evidence/1.9-beta-diagnostics-2026-10-20.md).
  - The separate daily installation count defaults on with a first-run notice,
    a local opt-out and a UTC-day token,
    a dedicated receiver, and private aggregate totals. Qualify delivery on the
    selected beta and staging receiver before enabling collection.
- [ ] `VS-1996` `P2` Improve compatible ZIP compression and develop an isolated native codec design.
  - Progress (2026-10-13): generated Unity text/meta measurements support targeted
    `Optimal` compression. A bounded LZ77 Python prototype has raw fallback and
    checksums; hostile framing and roundtrip tests run in repository validation.
    The experiment is excluded from product builds and currently compresses
    less densely than DEFLATE. Issue #786; preparation PR #736.
  - Acceptance: legacy ZIP readability, production backup readback and failure
    checks; traceable measurements and staged migration design. Production codec
    replacement requires independent readers, fuzzing, cross-platform and restore
    qualification; no new backup format is introduced for beta by this experiment.
    See [compression evolution](docs/COMPRESSION_EVOLUTION.md).
  - Second iteration (2026-10-14): original canonical Huffman coding shrinks
    generated YAML/code frames by 28.4%/33.3% against v0, with bounded codebooks,
    token sizes and exact bit/padding validation. Raw/LZ fallback counts full
    entropy framing. DEFLATE remains denser and faster; native independent readers
    and deeper match search remain open. No production codec/default is changed.
  - Third iteration (2026-10-15): bounded numeric context lanes preserve byte
    spelling and select complete broad/wide-only transform candidates. Generated
    numeric JSON shrinks 91.5% versus prior Huffman; ordinary YAML/code improve
    15.2%/7.5%, with Zstandard still denser/faster there. The transformed-zlib
    control exposes backend limits; no verified novelty or production rollout
    is claimed. See [current research evidence](docs/release-evidence/1.9-compression-structure-2026-10-15.md).
  - Fourth iteration (2026-10-15): a bounded content sampler selects one numeric
    or hexadecimal transform family. GUID-like lexemes preserve exact casing;
    full framed cost retains raw/LZ/Huffman fallback. No production registration
    or new beta prerequisite. See [hybrid evidence](docs/release-evidence/1.9-compression-hybrid-2026-10-15.md).
- [ ] `VS-1997` `P0` Require serviced runtimes and verify every included release framework.
  - All-branch follow-up (2026-10-15): 28 remote branches are classified; nine
    maintained preparations pass fresh full NuGet/runtime graph audits and 17
    other maintained sources have validated scoped backports. Five existing PR
    heads are updated; twelve protected targets await security PR integration.
    Stable #793 and Dev #794 retain review/merge-only protections; the 18 default
    alerts stay open until Stable is patched and reanalyzed. See
    [branch evidence](docs/release-evidence/1.9-runtime-branches-2026-10-15.md).
  - Scope (2026-10-14): October runtime advisories require .NET 10.0.13.
    Raise the SDK, runtime and coordinated Microsoft package baseline; reject
    vulnerable ASP.NET/Windows Desktop versions even when NETCore is updated.
    Reuse sole preparation PRs when applying the shared packaging standard.
    Issue #787; active preparation PR #736.
  - Acceptance: required Release checks, fresh dependency audit and real
    self-contained runtime/asset verification; malformed, duplicate, unknown and
    unserviced framework fixtures fail closed. Installed updates and platform
    qualification remain separate. See [runtime security](docs/RUNTIME_SECURITY.md).
  - Delivery (2026-10-14): all nine sole draft preparation PRs contain this
    standard, each with zero-warning Release checks and own metadata preserved.
    Active 1.9.0 five-RID outputs embed NETCore 10.0.13; default-branch alerts
    await reviewed integration. See [per-head evidence](docs/release-evidence/1.9-runtime-servicing-2026-10-14.md).
- [ ] `VS-1905` `P0` Add safe source/destination identity, overwrite previews,
  capacity checks, interruption semantics, and block validation.
  - Progress (2026-10-15): pure whole-disk previews bind operation, image root,
    generation and exact observed destination. Unknown/ambiguous identity,
    in-use/read-only targets, repository co-location, incompatible geometry and
    smaller/larger destinations refuse. Rechecking rejects changed selections.
    This is no device authorization or UI/worker integration; adapter freshness,
    native ancestry checks, interruption semantics and measured recovery remain open.
    See [preview evidence](docs/release-evidence/1.9-disk-preview-2026-10-15.md).
  - Linux observation increment (2026-10-17): bounded sysfs/proc reads collect
    device numbers, geometry, disk sequence and persistent identity candidates.
    Mount/swap use propagates across partitions and stacked-device relationships;
    shared identity aliases are ambiguous. Changed/incomplete scans return no
    devices. Namespace absence never becomes Offline or write permission.
    See [Linux observation evidence](docs/release-evidence/1.9-linux-block-inventory-2026-10-17.md).
  - Native target observation now binds a sealed stage to statx repository/
    staging devices, fresh kernel topology and read-only exclusive target
    descriptors. Unknown/stacked ancestry, repository conflicts, changed
    selection and unequal geometry refuse; observations expire after 30 seconds.
    Unknown use is not Offline or overwrite authority. Worker, exact consent,
    translated UI and device-write qualification remain open.
    See [native preview contract](docs/LINUX_RESTORE_TARGET_PREVIEW_1.9.md); #493.
    Hosted S2674 findings on 99773d2 identify two implicit empty-read probes;
    an explicit serialized binding operation now replaces them without reading
    bytes or changing expiry/authorization. Hosted reanalysis passes on b30e355;
    subsequent increments require their own exact-head checks.


  - Review exchange increment (2026-10-21): immutable, single-use descriptions
    bind operation/review UUIDs, verified image root/generation and the exact
    native target/range. New reviews supersede old ones; replies recheck fresh
    topology, ancestry and held identity, with monotonic expiry and no writes.
    This is not proof of human consent or authenticated execution authority;
    translated overwrite UI and the privileged writer remain open. See
    [review evidence](docs/release-evidence/1.9-overwrite-review-2026-10-21.md).

- [ ] `VS-1906` `P0` Produce bootable recovery media for supported UEFI
  systems with offline device discovery and recovery workflows.
  - Connected entry implementation (2026-10-29): separate media-only host and
    nonroot controller join the existing restore owner, with immutable-installation
    admission and owned operation storage. Native component measurements follow;
    this is not product boot media or a qualified profile. Graphical recovery,
    capture-source access and final package qualification remain open. See the
    [entry contract](docs/RECOVERY_ENTRY_1.9.md).
    Follow-up: the installed readonly-root consent loop now restores and verifies
    a synthetic 64 KiB image, removes owned successful staging and exits cleanly.
    The separate no-input case retains staging and leaves the target unchanged.
    The active Cocoa frame renders the complete English review. The teardown
    defect and collector correction remain historical; GUI/media, other locale
    rendering and full profiles remain unqualified. See the
    [native receipt](docs/release-evidence/1.9-installed-recovery-entry-2026-10-29.json).
    Hosted follow-up: remove unreachable source-cleanup checks and exercise real
    storage retention/cleanup through a confined CI filesystem fixture. Local
    non-Linux checks do not qualify those native branches; fresh hosted results
    and the unchanged quality gate remain required. See the
    [follow-up receipt](docs/release-evidence/1.9-recovery-storage-checks-2026-10-29.json).
- [ ] `VS-1907` `P0` Restore supported images to a disk or partition from the
  bootable environment.
  - Image discovery (2026-11-06): the offline wizard lists bounded recovery-copy
    candidates and retains manual folders under advanced options. Only the fixed
    copied-image parent becomes group-listable; originals stay private. Selection
    still requires isolated verification and independent fresh target consent.
    Native permissions and complete user/media recovery remain unqualified.
    See [the UI contract](docs/DISK_RECOVERY_UI_1.9.md).
  - Rendering proof (2026-11-04, fa0fea0): actual folder and terminal windows
    render after full admission. Keyboard/input, UI-close cleanup and recovery
    remain unqualified; BUG-19043/#826 owns the bare-X11 focus repair. Earlier
    failed staging/native checkpoints remain separate; no profile is qualified.
  - Timing diagnosis (2026-11-04, 99dc624): host admission takes 28.97 seconds;
    the controller's combined 30-second budget expires during closure hashing.
    A fixed five-minute startup maximum and independent 20-second owned cleanup budget
    now retain every guard and failure outcome. All 34 affected Release tests pass;
    new-source native qualification remains pending.
  - Native follow-up (2026-11-04, ce55f1f): authorized X11 succeeds, untrusted
    display/cookie access refuses. Controller admission still times out before
    a window, cleanup remains unconfirmed and the synthetic target is unchanged.
    Four fixed admission markers prepare measured diagnosis; no timeout or guard
    is relaxed. Separate Sonar gate fails; all support/release gates stay open.
  - Progress (2026-11-04): bounded local startup codes and strict inherited
    FIFO parsing diagnose the failed graphical launch without raw error text.
    The 119 affected startup/presentation/navigation tests pass; native GUI,
    X11 authentication and cleanup remain unqualified. Earlier 8c8b429 boot
    failed with no window and unchanged synthetic target.
  - Graphical controller integration (2026-10-30): separate localized Avalonia
    wizard, fixed authenticated X11/VT2 bootstrap, bounded VT1 physical-review
    handoff and truthful retained result screen. Controller Release build,
    112 focused cases, eight producer cases and both native compilations pass.
    Actual offline graphical boot/interaction, media/profile and package gates
    remain open; see the [entry contract](docs/RECOVERY_ENTRY_1.9.md).
  - Serialized controller interaction (2026-10-30): explicit image, target and
    exact-review choices share a receive/heartbeat loop with graceful cancellation.
    A headless adapter is explicit; physical overwrite authorization stays separate.
    This client boundary prepares the graphical provider without claiming an
    installed wizard or qualified media. See the [entry contract](docs/RECOVERY_ENTRY_1.9.md).
  - Admission/liveness regressions (2026-10-30): fixed-role identity, actual
    kernel observations inside the existing isolated storage fixture, inventory
    cancellation, preparation refusal and a real 20-second stalled-stage check.
    No production guards or quality thresholds change. On `264a896`, seven
    filesystem scenarios pass; Sonar remains 79.4% against 80%. Fresh results for
    the test-only increment remain separate; see the
    [entry contract](docs/RECOVERY_ENTRY_1.9.md).
  - Independent console supervisor (2026-10-29): the original native review now
    drives an actual root-owned VT interaction before the worker execution action;
    UI acknowledgment alone remains insufficient. Fixed device/session/foreground
    checks, queued-input flushing, bounded exact typing and cancellation preserve
    the existing native 30-second review. Nine labels are translated in all 19
    locales. Native checks use a disposable offline VM and synthetic keyboard
    input. That checkpoint left installed launch/storage open; their headless
    component evidence now appears under VS-1906 above. Installed UI, graphical
    consent, product media and full-profile/package qualification remain open
    under #495/#736.
    Eight native console/runner cases pass across two source-bound QA probes;
    final normal shutdown and independent target hashes are retained in the
    [console receipt](docs/release-evidence/1.9-recovery-console-2026-10-29.json).
  - Owned worker orchestration (2026-10-28): native staging, inventory, review
    and execution run under one transcript/resource owner. Wire confirmation and
    separate trusted-supervisor action are both required before execution.
    Heartbeat/cancel processing survives synchronous native entry; durable
    progress is coalesced after journal flush and never implies read-back success.
    Total-run/review bounds do not renew with heartbeat traffic. Channel/cleanup
    failures cannot manufacture a clean result. The 124 focused cases pass;
    installed supervisor, retained-storage lifecycle, complete UI/media and native
    profile/package qualification remain open. See the
    [source-bound receipt](docs/release-evidence/1.9-recovery-worker-owner-2026-10-28.json).
    Disposal follow-up: shared run/close/dispose completions preserve the first
    transport failure and release CTS only after native cleanup. The corrected
    49-case lifecycle checkpoint passes after exposing a close-error race; exact
    updated-head Sonar/CI remain separate. See the
    [disposal receipt](docs/release-evidence/1.9-recovery-worker-disposal-2026-10-28.json).
  - Stateful session integration (2026-10-28): consume channel frames in one
    correlated, single-use conversation, rejecting reordered setup, stale review
    acknowledgments and post-execution refusal. Preserve cancellation races and
    durable progress without manufacturing completion after channel failure.
    Bind owned restore preparation to the supplied channel operation identifier.
    Trusted launch, live execution/channel orchestration, UI/media and measured
    profile/package qualification remain open; see the
    [operation contract](docs/RECOVERY_OPERATION_PROTOCOL_1.9.md).
  - Typed response integration (2026-10-26): complete bounded inventory/review,
    durable-write progress and truthful terminal/refusal codecs before dispatcher
    and UI consumption. Review data stays correlated to the exact observation,
    operation and selection; it never becomes offline/device/human authority.
    Full-ack failures and cleanup uncertainty remain failures. Completed on
    October 28: 52 focused cases and 2,282 Core cases pass; the interrupted Core
    gate reused the unchanged successful build. Response schemas are internal;
    dispatcher/UI/media and release qualification remain open under #495 / #736.
  - Operation transport (2026-10-26): kernel-peer-bound single-operation framing
    checks direction, operation, sequence and lengths before body allocation.
    Image handoff uses exactly two read-only regular-file descriptors, with no
    privileged opening of UI paths. Native independent cross-UID fault tests
    exercise ownership, replay, cancellation and truncated/surplus descriptors.
    This supplies transport, not supervisor/build/role/device/human authority.
    The read-only helper gains no writable endpoint; trusted launch/dispatcher,
    UI/media and release/support qualification remain open. See the
    [protocol and measured scope](docs/RECOVERY_OPERATION_PROTOCOL_1.9.md).
    The subsequent full native run passes 153 checks, including source-stream
    disposal during send backpressure and wrong-phase rights cleanup. Fresh
    local Release passes 2,230 Core cases; the Linux-only fixture's exclusive
    source-open error is corrected for the next hosted verification.
    The subsequent S3869 refinement uses native close-on-exec descriptor copies
    instead of borrowed SafeHandle numbers or manual dangerous references. Original
    streams can close while the sender waits; both owned copies are reclaimed.
  - Recovery UI increment (2026-10-26): select an image folder, run isolated
    Linux x64 content/layout inspection and cancel verification from Recovery.
    All 19 locales translate status and limitations without resetting selection.
    macOS/Windows show the Linux recovery requirement and never parse hostile
    images in-process. This is inspection only; writable authorization/media
    integration and actual screenshot/platform qualification remain open.
    See [the UI contract](docs/DISK_RECOVERY_UI_1.9.md).
  - Owned operation integration (2026-10-25): one internal worker-side owner now
    consumes a single review, releases its read-only exclusive claim, verifies
    staged bytes, reobserves selection, acquires the durable journal/native target,
    runs real write/read-back and closes every resource. Duplicate calls do not
    cancel the active owner; disposal and deadlines preserve interrupted/uncertain
    evidence. Trusted offline execution and actual human/worker authorization
    remain caller preconditions; no new public writable endpoint is added.
    Native full-OS capture/independent recovery restart/restore/restored boot now
    pass on a 3 GiB UEFI/ext4 source, with 512/4096 partial-write fault checks.
    See [source-bound results](docs/release-evidence/1.9-owned-restore-2026-10-26.md).
    Product worker authorization, UI/media, support and release gates stay open.
    Hosted S8949 follow-up explicitly preserves uncancellable ownership/cleanup
    waits; fresh Release checks pass while original native evidence stays bound.

  - Reader-first integration (2026-10-22): staging requires isolated preflight and
    sealed-copy parsing with identical bounded facts/hash. Parent-side bounded
    hashing binds exact private metadata/payload bytes; the write engine checks
    these before Started and verifies full target hash equality without parsing
    hostile metadata/GPT. Preview/opener consume bounded geometry rather than
    declared origin graphs. No fallback exists for a missing/failed reader. Native
    authority, installed worker trust, media/UI and full recovery remain open.
    See [integration evidence](docs/release-evidence/1.9-reader-staging-2026-10-22.md).
  - Progress: a temporary-file reconstruction prototype stages payloads during
    verification, reconstructs raw/zero extent maps and hashes target read-back.
    Synthetic Capture → Validate → Reconstruct → Validate passes without the
    original source; corruption, changed input and cancellation cases are covered.
    No physical destination is opened. Offline media, device authorization,
    isolated worker and measured disk restore remain open. See
    [file reconstruction evidence](docs/release-evidence/1.9-file-reconstruction-2026-10-13.md).
    Raw-profile staging now owns a bounded metadata snapshot, verifies before
    allocation and after copying, persists private read-only permissions and
    reopens matching inodes without writable descriptors before returning an
    independently verified sealed session. Changed original inputs cannot
    substitute bytes after staging. Device authority, worker/media, lifecycle
    cleanup and the actual five-stage recovery loop remain open.
    See [staging contract](docs/RAW_IMAGE_STAGING_1.9.md); issue #495, PR #736.
  - Write-engine increment (2026-10-21): an internal engine revalidates sealed
    bytes, binds image/operation/review/target geometry, records intent before
    bounded writes and acknowledges only after target flush and durable journal
    return. Full target content/GPT read-back precedes a byte-verification result;
    failures retain acknowledged and uncertain ranges without rollback/resume.
    A Linux x64 adapter adopts an already-held writable block descriptor, refusing
    ordinary files, changed identity, append/direct modes and missing close-on-exec.
    It opens no target path and supplies no device/offline authority. Public
    restore, trusted broker/journal acquisition, independent media and complete
    filesystem/boot qualification remain open. See the
    [write-engine contract](docs/RAW_DEVICE_RESTORE_1.9.md).
  - Private journal increment (2026-10-22): the product now creates a separately
    named private ext4 journal outside the restore target, with independent
    before/after topology checks and preallocation before publication. Fixed-size
    versioned records bind operation/image/review/geometry and form a SHA-256
    chain; state and range order are validated before each durable append.
    Failed/unconfirmed appends latch closed. Inspection distinguishes incomplete,
    interrupted, failed and byte-read-back histories without authorizing resume.
    Device/worker authority, image isolation, media/UI and full qualification
    remain open. See [journal contract](docs/RAW_RESTORE_JOURNAL_1.9.md).
- [ ] `VS-1908` `P1` Record clone, validation, boot, and restore evidence with
  source-machine and tool-version identity.
- [ ] `VS-1909` `P0` Qualify the complete clone-to-bootable-recovery path on
  representative hardware and virtual machines.

- [ ] `BUG-19012` `P1` Diagnose and resolve Linux startup blocked before the desktop window.
  - Progress: the installed 1.8.9 process was blocked in native font-manager
    initialization. Relaunch now passes initialization; visible-window and login
    qualification, triggering input and durable remediation remain open.
    See [the evidence ledger](docs/release-evidence/linux-startup-2026-10-04.md).
    _(Issue #751; preparation PR #736.)_

- [ ] `BUG-19001` `P0` Require explicit confirmation for quiet and unattended CLI project removal.
  - Scope: reject removal without --yes when --quiet is set or standard input
    is redirected, before touching configuration or the database; preserve
    interactive confirmation and source/backup-file safety on both command routes.
  - Acceptance: rejected removal preserves registration and snapshot history;
    explicit --yes still works; scripts receive a nonzero result and actionable
    stderr guidance. Two isolated cases reproduced the old deletion behavior.
  - Tracking: [issue #699](https://github.com/ATAC-Helicopter/VaultSync/issues/699);
    the implementation and passing regression evidence await release integration.
- [ ] `BUG-19009` `P1` Run required release checks for embedded documentation changes.
  - Scope: CI/CodeQL/Sonar PR and integration triggers must include docs-only
    changes; bundled CLI guides change executable content and require validation.
  - Acceptance: protected release PRs emit every required check context while
    preserving existing OS jobs and source-analysis gates. Related #736 and #747.

- [ ] `BUG-19010` `P1` Keep managed and native rendering package versions aligned.
  - Scope: qualify all eleven SkiaSharp/HarfBuzzSharp packages together; retain
    ABI/security pins and remove only dependencies without active consumers.
  - Tracking: [issue #749](https://github.com/ATAC-Helicopter/VaultSync/issues/749).
- [ ] `BUG-19011` `P1` Preserve CLI behavior across the Spectre command API upgrade.
  - Scope: port async overrides atomically with 0.57.2; qualify flat, discovery
    and future resource variants without moving features between releases.
  - Tracking: [issue #750](https://github.com/ATAC-Helicopter/VaultSync/issues/750).

- [ ] `BUG-19013` `P1` Decode repository tracking command output as UTF-8.
  - Scope: The complete GitHub ID audit must decode Unicode output on Windows without locale-dependent reader failures; decoding errors must never allocate IDs.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #766; related development/maintenance issue #673.

- [ ] `BUG-19014` `P1` Preserve unfinished History drafts during snapshot refresh.
  - Scope: Same-snapshot refresh and transient selection callbacks must retain unfinished label, note and tag edits.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #768; related development/maintenance issue #501.

- [ ] `BUG-19015` `P1` Keep last-page saves ordered during rapid navigation.
  - Scope: An older asynchronous page save must never overwrite the newest visited startup location.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #769; related development/maintenance issue #501.

- [ ] `BUG-19016` `P1` Keep project names readable in narrow desktop cards.
  - Scope: Narrow project cards must retain visible project names beside snapshot statistics.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #767; related development/maintenance issue #501.

- [ ] `BUG-19017` `P1` Restore the saved page before accepting initial navigation.
  - Scope: A delayed startup callback must never override the first deliberate user navigation.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #770; related development/maintenance issue #501.

- [ ] `BUG-19018` `P1` Enforce consistent qualification JSON nesting limits.
  - Scope: Qualification parsing must enforce the same 64-container limit across supported Python runtimes.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #771; related development/maintenance issue #575.

- [ ] `BUG-19019` `P1` Reject future-dated checks in recovery confidence.
  - Scope: Future verification and drill observations must not make recovery confidence FullyVerified.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #772; related development/maintenance issue #576.

- [ ] `BUG-19020` `P0` Reject ambiguous and growing qualification evidence input.
  - Scope: Duplicate keys, non-finite or invalid UTF-8 JSON and evidence files growing beyond the byte budget must reject.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #773; related development/maintenance issue #575.

- [ ] `BUG-19021` `P0` Reject recovery evidence predating valid engine approval.
  - Scope: Approval recorded after a recovery run must never retrospectively qualify that run.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #774; related development/maintenance issue #575.

- [ ] `BUG-19022` `P1` Handle root-owned AppImage extraction during packaging.
  - Scope: AppImage packaging must handle the retained root-owned extraction case without weakening archive or workspace containment.
  - Acceptance: retained regressions pass; owning release integration remains required.
  - Tracking: issue #775; related development/maintenance issue #673.

- [ ] `VS-1994` `P1` Refresh desktop dependencies and simplify storage charts.
  - Scope: service Avalonia, Dapper and the xUnit runner; replace the two
    LiveCharts summaries with native Avalonia drawing and retain ABI/security
    overrides, localized legends, sort order and empty/error behavior.
  - Progress: three LiveCharts packages removed; local builds, proportion tests
    and Windows/macOS native offscreen rendering pass. Installed desktop
    acceptance remains open. See the [dependency audit](docs/release-evidence/1.9-desktop-dependencies-2026-10-12.md)
    and [macOS render evidence](docs/release-evidence/1.9-desktop-macos-2026-10-13.md).
  - Tracking: issue #776; preparation PR #736; Project In progress.

- [ ] `BUG-19023` `P2` Remove stale beta claims from Linux package metadata.
  - Scope: make the `.deb` and AppImage AppStream release descriptions accurate
    for the selected target version without implying unqualified beta features.
  - Acceptance: both package templates use release-neutral text, the packaging
    script passes syntax validation, and owning release integration remains open.
  - Tracking: issue #777; preparation PR #736.

- [ ] `BUG-19024` `P1` Keep macOS beta bundle versions valid and monotonic.
  - Progress: the builder now maps `X.Y.Z-beta.N` to numeric short version
    `X.Y.Z` and build `X.Y.(1000*Z+N)`; stable uses `X.Y.(1000*Z+999)`.
    The exact target is retained in bundle metadata and the DMG filename.
    Native synthetic beta/stable DMGs pass plist, signing and checksum checks.
  - Acceptance: beta and stable bundle fields are valid, beta builds have
    traceable increasing build numbers, package identity remains coherent, and
    actual beta package inspection and predecessor upgrade still pass.
  - Tracking: issue #778; preparation PR #736; see the
    [native fixture record](docs/release-evidence/1.9-macos-beta-bundle-2026-10-13.md).

- [ ] `BUG-19035` `P1` Preserve beta and candidate identities in packaged builds.
  - Scope: replace hardcoded stable compiler metadata with validated beta,
    candidate or stable identity for all six release packaging commands.
    Runtime update source, signing/qualification gates and asset names stay intact.
  - Acceptance: executed workflow-policy regressions and actual compiled beta
    metadata match; owning release/package qualification remains open.
    Issue #811; sole draft preparation PR #736; Start 2026-10-20,
    Target 2027-03-26; Project #7 In progress, Release, P1, 1.9.x.
- [ ] `BUG-19034` `P1` Resolve measured Sonar safety findings and coverage omissions.
  - Scope: review the first restored PR analysis, harden release-tool arguments
    and report output, make navigation cancellation ownership explicit, and
    measure existing compression tests alongside scripts without weakening gates.
    Preserve deterministic benchmark fixtures; review non-security PRNG use honestly.
  - Acceptance: focused safety regressions, required Release validation and an
    actual current-head PR quality gate pass with unchanged thresholds.
  - Tracking: issue #810; sole preparation PR #736. Initial restored analysis
    ec202c1 found four reliability/nine security findings and 62.2% new coverage.
    Hosted 1a777b0 measured 83.6% coverage and zero reliability findings; the
    signing-option follow-up on 6ee344e now passes the actual hosted gate after
    documented false-positive review; release-gated integration remains open.


  - Draft follow-up (2026-10-21): hosted d798e58 reports S8707 on CLI-selected
    JSON input paths. Remove file/directory overrides, select fixed workspace
    inputs by phase, bound UTF-8 JSON to 2 MiB and reject outside/traversal,
    symbolic/hard links and changed descriptors. Preserve exact asset/signature
    checks; new regressions and exact-head reanalysis are required. See
    [boundary evidence](docs/release-evidence/1.9-draft-input-boundary-2026-10-21.md).
  - Peer interop follow-up (2026-10-21): hosted 6a69f75 reports S3869 on
    manual handle extraction. Replace it with a close-on-exec epoll monitor
    and SafeHandle parameters protected automatically across native calls.
    Retain exact peer-exit checks, including inherited sockets; release both
    owned descriptors. See [interop evidence](docs/release-evidence/1.9-peer-safe-interop-2026-10-21.md).
  - Restore cleanup follow-up (2026-10-21): hosted fcb47e8 reports S2583 on
    cleanup-state assignment inside finally. Existing success/cleanup-failure
    tests exercise both outcomes; replace the implicit flag with a separately
    returned release outcome and preserve disposal after unexpected exceptions.
    No rule/threshold change or suppression; current source requires its own
    Release, native write/read-back and hosted checks. See
    [cleanup evidence](docs/release-evidence/1.9-restore-cleanup-2026-10-21.md).

- [ ] `BUG-19037` `P1` Reject incomplete remote tracking snapshots.
  - Scope: use counted GraphQL issue/PR cursor connections for work tracking;
    preserve unique identities, full labels/assignees and body-based ID reservation.
    REST enumerations missing existing records must never pass an audit or allocate.
  - Acceptance: actual complete remote counts and current/family audits pass;
    truncated/changing/duplicate/cyclic/error snapshots fail before mutation.
  - Tracking: issue #813; preparation PR #736; source-bound evidence in
    [remote audit checks](docs/release-evidence/1.9-tracking-cursors-2026-10-22.md).

- [ ] `BUG-19036` `P0` Reject stale buffered reads from sealed recovery files.
  - Scope: read-only sealed metadata/payload descriptors must observe current
    inode bytes across inspection/hash/copy seeks, without retained managed
    read buffers hiding controlled owner mutation.
  - Acceptance: ordinary-file native regression and isolated staged restore
    refuse changed metadata/payload before Started or any write; retain final
    hash verification, privacy and all release qualification gates.
  - Tracking: issue #812; preparation PR #736; source-bound results in
    [integration evidence](docs/release-evidence/1.9-reader-staging-2026-10-22.md).

- [ ] `BUG-19025` `P1` Restore SonarCloud pull request analysis.
  - Coverage collection follow-up (2026-10-22): the `ubuntu-latest` rollout
    selected Ubuntu 26.04 and the profiler emitted an empty report despite
    passing tests. Pin the previously measured Ubuntu 24.04 runner and reject
    missing/empty/test-only coverage before import; keep quality thresholds
    unchanged. The inspector's hosted maintainability findings are also refined.
    Local/native and exact-head hosted results are recorded separately in
    [follow-up evidence](docs/release-evidence/1.9-sonar-coverage-2026-10-22.md).
  - Scope: SonarCloud rejects PR metadata after successful build and coverage
    on #736 and the other 1.9 preparation PRs; `Dev` branch analyses pass.
  - Acceptance: verify the project repository binding and GitHub app access,
    then obtain a successful SonarQube PR check on the actual #736 head.
  - Tracking: issue #779; preparation PR #736; see the
    [diagnosis](docs/release-evidence/1.9-sonarqube-pr-2026-10-13.md).
    October 19 authenticated inspection found the organization unbound while
    the project claimed BOUND. Approved GitHub access is limited to VaultSync;
    organization and project bindings are now verified. Current-head analysis
    passed on 6ee344e, verified October 20; release-gated integration remains open.
    See the October 19 follow-up evidence and its verified outcome.

- [ ] `VS-1980` `P1` Prepare 1.9.0 release identity, kickoff, and repository tracking.
  - Receipt input hardening (2026-11-10): remove caller-selected file paths;
    inspect only the two fixed runner receipts, rejecting escapes, symlinks,
    hardlinks, nonregular/replaced files and ambiguous JSON. Fifteen focused
    Python tests pass; fresh hosted security/coverage results remain required.
  - Source binding (2026-11-10): explicitly check out the PR head, verify Git
    identity before builds, pin scanner revision and reject native receipts
    whose source, compiled revision or checkout differ. Nine focused Python
    tests pass; fresh hosted execution remains required. Refs #673 in #736.
  - Routing update (2026-10-26): integrate #820 revision 3bea6e5, replacing
    three-child/Terra High defaults with two children/Terra Medium while retaining
    every release gate. The static workflow uses existing pinned actions. Local
    token metadata is measurable, but unmatched tasks and missing Plus debit
    cannot establish savings. Private counters stay outside GitHub.
  - Task routing (2026-10-26): integrate #820 into #736 with source history and
    the full existing AGENTS.md preserved. Every role inherits repository gates,
    assigned interfaces/write sets and cleanup. A read-only Luna Low rehearsal
    passed; active coordinator hot-switch and provider spending enforcement are
    not claimed. See [routing contract](docs/CODEX_ROUTING.md).
  - Workspace lifecycle (2026-10-26): AGENTS/CONTRIBUTING retain existing gates
    and add owned-run inventories, peak-space budgets, cleanup on completion,
    native UI/crash checks and exact-head Sonar verification. The maintainer
    removed the local VM/ISO lab; historical receipts remain, but those inputs
    are unavailable for fresh native tests. See [workspace contract](docs/VALIDATION_WORKSPACES.md).
  - Tracking reconciliation (2026-10-15): the initial family audit covered 102
    canonical IDs; BUG-19033 raises the current checked total to 103. All 41 active-release owners already existed; 34 required
    issue/Project metadata repairs, including 57 native fields. `./dev audit`
    now checks exact milestones, unique labels, owners, status and traceable
    dates before pushes; unavailable/partial data cannot pass. VS-1943's missing
    conditional record is #791, closed as not planned because VS-1811 shipped.
    Release-gated issues stay open. See [audit evidence](docs/release-evidence/1.9-tracking-audit-2026-10-15.md).
  - Editorial placement (2026-10-14): development diaries, Reddit drafts and
    publication packages are retained in the private editorial workspace and
    removed from the current public tree. Technical release evidence remains
    tracked separately. The [new article](https://fglabs.dev/devlog/vaultsync-190-following-the-files)
    is published from the private site source. Automatic product notifications
    are website-owned work under fglabs-site #25/#43; the new article has a
    provider-confirmed delivery. VaultSync beta gates remain open.
  - Progress: the [beta readiness snapshot](docs/release-evidence/1.9-beta-readiness-2026-10-13.md)
    records current build/CI evidence, open architecture and measured recovery
    gates, and the versioned beta workflow. Complete 1.9.0 feature scope is now
    required for beta; the asset workflow now refuses a 1.9.0 beta with no
    qualified disk profile. Suffix and date remain unset. Stable target: 2027-03-26.
  - Current [October 20 readiness](docs/release-evidence/1.9-beta-readiness-2026-10-20.md)
    records native capture, sealed staging and target observation at 99773d2
    (1,737 Core / 242 Python; 43 native cases), without claiming the absent
    worker/write/media/UI/complete-loop/upgrade/package gates. Four candidates
    remain unqualified; no beta version or publication is selected.
  - Scope: synchronize version consumers, canonical/public metadata, historical
    1.8.9 publication, release contract, milestone, labels, project fields, and
    the release/1.9.0 draft PR into Dev; retain existing dates and immutable IDs.
  - Acceptance: metadata validation and roadmap/project audits pass; the current
    stable remains 1.8.9; disk support and predecessor upgrades remain unqualified
    until their owning gates have evidence.

Today’s audit, dependency reduction, immutable ID crosswalk and one-PR-per-release
tracking are recorded in [the daily ledger](docs/release-evidence/1.9-work-2026-10-03.md).
The assembled 1.9.0 release PR is #736; protected preparation refs retain their
history and are not rewritten merely to consolidate review.

### 1.9.0 stable release gate

- upgrades from exact `1.8.9` preserve existing repositories and user settings;
- source and destination cannot be confused silently;
- destructive actions require an exact wipe/overwrite preview;
- interrupted clones are rejected or safely resumable;
- clone verification detects incomplete or corrupt images;
- recovery media boots independently of the installed OS;
- supported images can be restored from that environment;
- restored media passes the documented validation procedure;
- limitations for filesystems, encryption, Secure Boot, and live-system
  capture are explicit;
- no claim of universal bare-metal recovery is made.

## 1.9.1 — Clone Explorer

**Evidence clarification:** VS-1911–1914 read-only browsing, extraction and
image comparison demonstrate only their declared bytes/format scope. A file
being extractable or a partition being parsable does not certify application
consistency or an independently bootable system. Unknown format/metadata and
truncated reads remain explicit. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1911` `P1` Browse supported image partitions and files read-only.
- [ ] `VS-1912` `P1` Search and selectively extract files from images.
- [ ] `VS-1913` `P1` Inspect image creation, verification, and compatibility.
- [ ] `VS-1914` `P2` Compare supported clone images where safe and practical.
- [ ] `VS-1915` `P0` Introduce the adaptive 1.9 shell and typed route/state
  infrastructure without removing the existing workflow views.
- [ ] `VS-1916` `P1` Migrate Dashboard and Recovery entry points into
  goal-oriented home and recovery workspaces.
- [ ] `VS-1977` `P1` Add CLI discovery, contextual help, and shell completion.
  - Scope: task-oriented help and examples, Bash/Zsh/PowerShell completion,
    stable-ID discovery, clear command suggestions, and packaged executable/PATH
    guidance for Windows, macOS, and Linux.
  - Acceptance: a user can discover and complete a backup, inspection, or safe
    restore task from terminal help; generated completions track the command tree
    and installation instructions work on supported packages.
  - Progress: the no-argument introductory UI now has a compact text logo, purpose,
    website/repository/release/documentation links, six starter commands, and help
    pointers. Root help remains separate. The `docs` discovery command and generated
    Bash/Zsh/PowerShell command/option completion and `--task`/`--output` value
    suggestions are implemented on the shared 1.9 branch. The handbook documents
    packaged tool/PATH setup, and `docs --task` exposes focused workflow examples.
    Stable-ID discovery, richer contextual
    suggestions, and supported-platform completion qualification remain.
- [ ] `VS-1978` `P1` Publish a practical CLI handbook and script migration guide.
  - Scope: quick start, command reference, bulk workflows, JSON/exit-code
    contracts, cron/systemd/Task Scheduler examples, credentials, troubleshooting,
    cancellation, legacy migration, and recovery runbooks.
  - Acceptance: executable examples run against disposable data on supported
    systems; each command documents mutation, verification scope, and failure
    behavior; a script author can migrate without guessing.
  - Progress: `docs/CLI.md` covers concepts, configuration precedence, workflows,
    structured results, automation safety, and limits. A complete reference is
    generated from help for every registered grouped and compatibility command.
    The handbook, task guides, and reference are embedded, packaged, and printed
    by `docs --full`; online access uses `docs --open`/`--url`. Disposable inspection,
    scheduler recipes, and migration instructions are drafted; supported-platform
    qualification and independent recovery runbooks remain.

- [ ] `BUG-19008` `P1` Isolate captured CLI console writers during Windows qualification.
  - Scope: initialize/save the original Spectre console before redirecting stdout
    and restore both consoles before disposing captured writers.
  - Acceptance: bundled documentation/completion assertions and later restore/
    self-test output pass on Windows; no disposed output writer leaks across tests.
  - Evidence: PR #737 Windows job 111221779954 reproduced the failure; the fix
    is prepared on fix/1.9.1-console-isolation and awaits native revalidation.

## 1.9.2 — Portable Recovery

**Evidence clarification:** VS-1931–1934 and VS-1976 must prove supported
clean-machine discovery/restore and the actual bytes checked, separately
recording missing keys/readers, incompatible versions and service/app state
not evaluated. Portability of bytes does not imply portability of secrets,
drivers or application licensing. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


Portable recovery moves ahead of offsite expansion because provider support is
not a recovery path until a fresh installation can discover, inspect, unlock,
restore, and verify supported portable data. Existing identifiers remain
unchanged because work IDs are immutable and do not encode the patch number.

The primary failure scenario is loss of the original host, its installed app,
its local application database, and its credential store. The portable metadata
database may also be missing or damaged. Supported recoverable payloads must
not silently become unrecoverable solely because the local catalog is gone.
Encryption still requires independently available authorized recovery material.
See [the portable recovery and Object Lock qualification contract](docs/RECOVERY_PORTABILITY_AND_OBJECT_LOCK.md).

- [ ] `VS-1931` `P0` Ship a standalone desktop restore utility.
  - Scope: independently inspect supported backup payloads on a clean machine
    without the original VaultSync installation, local database, or settings;
    use portable metadata when intact, but offer bounded read-only discovery
    where the supported payload format permits it.
  - Acceptance: recover a supported fixture into a separate directory with
    byte-level verification after removing the source host/local catalog;
    corrupted, unsupported, incomplete, ambiguous, or encrypted-without-key
    payloads fail visibly and safely.
- [ ] `VS-1932` `P1` Generate an emergency recovery kit.
  - Acceptance: verifiable utility, offline instructions, supported-format
    information, and a source-preservation checklist work without network or
    credentials embedded in the kit.
- [ ] `VS-1933` `P0` Publish the supported backup and encryption format
  specification.
  - Acceptance: versioned reader documentation, discovery rules, integrity
    coverage, encryption/compression descriptors, and fixture examples distinguish
    shipped 1.8 payloads from qualified 1.9 images.
- [ ] `VS-1934` `P0` Define compatibility, migration, deprecation, and
  emergency read-only policies.
  - Acceptance: unknown/newer versions fail closed; the only surviving copy
    is never rewritten for inspection; supported versions, credential
    dependencies, and documented recovery limits are explicit.
- [ ] `VS-1935` `P1` Migrate History, Snapshot Explorer, and Settings into
  focused activity, inspection, and management workspaces.
- [ ] `VS-1976` `P0` Add independent headless recovery through the reworked CLI.
  - Scope: discover, inspect, unlock, plan, restore, and verify supported portable
    repositories without the original database; add image commands only through
    the approved engine/environment and preserve explicit privilege boundaries.
  - Acceptance: a clean isolated machine recovers supported recorded content
    without the original installation; credentials remain private, unsupported
    formats stay unmodified, and destructive plans require exact target identity.

### 1.9.2 release gate: clean-machine proof

- A disposable test restores representative supported payloads after the
  original host and application database are made unavailable.
- Missing/corrupt portable metadata, wrong/missing key, tampered/incomplete
  payload, and unsupported format produce distinct safe outcomes.
- Recovered files are independently verified, without modifying the only
  surviving source; evidence states coverage and limits.

## 1.9.3 — Offsite Protection

**Evidence clarification:** VS-1923–1925 and VS-1927 distinguish remote
object/manifest presence, retrievable verified bytes, actual independent
clean-machine restore, and provider/account/key failure correlation. Successful
upload or health scoring alone must not claim recoverability or site
independence. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1921` `P0` Add resumable S3-compatible object-storage destinations.
  - Acceptance: supported provider capabilities, versioning, integrity, and
    Object Lock support are probed rather than inferred from the S3 protocol.
- [ ] `VS-1922` `P1` Add Backblaze B2 and SFTP destination profiles.
- [ ] `VS-1923` `P0` Validate remote manifests and clean incomplete uploads.
  - Acceptance: only complete verified backups are exposed for recovery;
    object-version IDs are retained when needed and interrupted/orphan cleanup
    does not delete protected versions or bypass retention.
- [ ] `VS-1924` `P1` Explain immutability, object lock, retention, and cost.
  - Acceptance: document governance/compliance, legal holds, version-specific
    retention, delete markers, expiration, lifecycle and storage cost, and
    provider-specific unsupported behaviors without a false protection claim.
- [ ] `VS-1925` `P1` Prove clean-machine recovery from supported offsite data.
  - Acceptance: real restore tests from disposable Object Lock/versioned buckets
    cover protected-version retention, same-key rewrites, delete markers,
    retention-aware cleanup, and verified recovery without the original
    local catalog; log negative/blocked cases as evidence.
- [ ] `VS-1926` `P1` Migrate Projects, Backups, and Schedule into one
  progressive-disclosure Protection workspace.
- [ ] `VS-1927` `P1` Add multi-destination health scoring and safe,
  explainable automatic failover.

### 1.9.3 release gate: protected offsite recovery

- Each qualified provider demonstrates an actual version-pinned restore from
  an isolated bucket with retention enabled; pass/fail evidence must distinguish
  retention claims from restored-and-verified bytes.
- No deletion, overwrite, retry, or automatic cleanup path silently bypasses
  retention, hides a recoverable locked version behind a delete marker, or
  treats an unsupported Object Lock endpoint as protected.
- No new obligation is added to the unchanged 1.9.0 scope.

## 1.9.4 — Unified Recovery Experience

**Evidence clarification:** VS-1942/1944 present distinct, accessible
results for payload check, tested restore/read-back, measured boot, optional
application checks and failure-domain assumptions. Each shows freshness,
profile, unsupported/not-run states and scope; a single green "fully
recoverable" badge is not a substitute. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1941` `P0` Complete unified project, file, image, storage, and
  recovery navigation and retire the legacy shell after parity.
- [ ] `VS-1942` `P1` Add a shared Recovery Inspector across recovery types.
- [x] `VS-1943` `P2` Revisit project groups and high-density organization if
  `VS-1811` moved out of 1.8.
  - Conditional disposition (2026-10-15): not activated. VS-1811/#363 shipped
    in 1.8, so #791 records the linked proof and closes as not planned. This
    resolves the condition without claiming new 1.9.4 functionality or changing
    its manifest ownership; no beta feature is removed.
- [ ] `VS-1944` `P0` Qualify the complete 1.9 interface across supported
  widths, scaling, keyboard, screen-reader, theme, and interrupted-work states.

## 1.9.5 — Continuous Recovery Assurance

**Evidence clarification:** VS-1951–1954, VS-1956 and VS-1979 own
opt-in scheduled verification and drills, explicit staleness, bounded
structured reporting and policy-visible limitations. Automatic VM boots
are optional only for qualified/trusted profiles; never execute arbitrary
backup contents or application scripts by default. Application probes
need separate consent, isolation and supported-check contracts. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1951` `P1` Schedule full verification and recovery drills.
- [ ] `VS-1952` `P1` Add user-controlled stale, missed, offline, credential,
  and offsite alerts.
- [ ] `VS-1953` `P1` Add CLI and structured headless recovery reporting.
- [ ] `VS-1954` `P2` Add multi-machine summaries without introducing hidden
  telemetry or mandatory hosted services.
- [ ] `VS-1955` `P2` Add explicit local automation hooks for approved backup,
  verification, and restore events.
- [ ] `VS-1956` `P2` Bring the CLI to documented parity with stable,
  automation-safe desktop workflows.
- [ ] `VS-1979` `P0` Qualify the CLI rework and script compatibility across supported platforms.
  - Scope: qualify the accumulated command/output contracts, aliases and migration,
    non-TTY/scheduler use, shell quoting, bulk partial failures, cancellation,
    encrypted/unavailable destinations, clean-machine restore, and packaged CLI.
  - Acceptance: representative power-user scripts and independent recovery
    runbooks pass on Windows, macOS, and Linux; no misleading success or secret
    output remains; results provide evidence for VS-1956 parity closure.

### Preserved CLI implementation cohort

The following work is retained under its original ID, with release ownership
moved from 1.9.0 to 1.9.5. Local evidence predating realignment is historical
implementation evidence, not stable release qualification.

- [ ] `VS-1972` `P0` Audit the CLI and approve command, behavior, and compatibility contracts.
  - Scope: inventory existing commands and core-service gaps; define resource/action
    naming, selectors, stable IDs, config precedence, errors, mirror-versus-backup
    semantics, restore/verification scope, aliases, and deprecation policy.
  - Acceptance: each current command has a keep, change, replace, or retire decision;
    incompatible changes have migration examples and a defined compatibility window.
  - Progress: command inventory and initial compatibility/behavior decisions are
    in [the CLI rework audit](docs/CLI_REWORK.md); review/integration remains pending.
- [ ] `VS-1973` `P1` Rebuild CLI commands around consistent tasks and shared services.
  - Scope: implement the approved tree for projects, destinations, backups,
    snapshots, history, verification, restore, configuration, and diagnostics;
    add filtering, bulk selection, plan/dry-run, and explicit per-item results.
  - Acceptance: useful terminal workflows use the same safety and storage contracts
    as the desktop; live mirroring cannot masquerade as a recorded recovery point;
    supported legacy invocations retain their documented behavior or migration path.
  - Progress: grouped projects, snapshots, and recovery routes plus explicit mirror
    naming reuse existing handlers; projects discover now exposes source-folder
    discovery. Read-only projects show accepts literal names or explicit IDs;
    listing supports name/preset filters and limits; snapshot show/history and
    bounded same-project diffs now have versioned read-only results; watch accepts
    explicit --db. Project-scoped backup list/show/verify now cover records and
    full, unencrypted folder payloads. Full folder backup creation with explicit
    destination and dry-run now uses the shared service. Read-only verify-all
    checks bounded records across projects with per-backup outcomes. Backup
    creation/restore bulk mutations and format parity remain.
- [ ] `VS-1974` `P0` Establish reliable CLI output and unattended-operation behavior.
  - Scope: versioned JSON and streaming result contracts, stable exit codes,
    stdout/stderr separation, TTY-aware progress/color, no-prompt mode, safe secret
    input and redaction, Ctrl-C cancellation, and explicit partial-failure results.
  - Acceptance: redirected and scheduled commands terminate without interactive
    prompts; machine output parses without log/progress contamination; failures,
    cancellation, unsupported scope, and partial results have documented outcomes.
  - Progress: raw argv logging is removed; BUG-19001 owns the confirmed quiet
    removal defect. Project list/show implement explicit v1 JSON envelopes,
    read-only project, snapshot-history, and bounded diff inspection, plus parse/
    selection/operational errors; remaining workflows and uniform unattended contracts
    remain pending. BUG-19002 owns
    watcher shutdown/draining; quiet startup and cancellation exit 130 are implemented.
    Snapshot and mirror service diagnostics now use the private CLI log rather
    than contaminating quiet or preview output. Mirror, verify, and restore now
    read existing databases without initializing them and report missing stores
    on stderr. Backup list/show/verify also use read-only v1 results; failed
    folder verification carries bounded details without leaking storage paths.
    Backup and snapshot creation now return v1 results; shared-service
    diagnostics stay in the private CLI log. Live mirror/sync and verify also
    return opt-in v1 results while preserving legacy output. Doctor now returns
    versioned check results without initializing an absent database.
    Watch dry runs now terminate with a read-only plan and opt-in `watch.plan`
    JSON, without snapshot, transfer, or configuration writes. Live event
    framing, uniform cancellation, and the remaining unattended contracts remain.
- [ ] `VS-1975` `P1` Make CLI backup, inspection, verification, and restore useful for power users.
  - Scope: repeatable multi-project tasks, filters and selectors, recorded backup
    and snapshot inspection, selective safe restore, integrity evidence, destination
    diagnostics, and previewable retention using qualified shared services.
  - Acceptance: isolated end-to-end examples protect and recover recorded bytes;
    protected points survive bulk operations; per-item evidence and failures are
    inspectable; unavailable or unsupported combinations fail explicitly.
  - Progress: snapshot show exposes identity, size/change summaries, History
    markers, and recorded-backup reference counts without claiming payload
    availability or integrity. The Windows mirror runner no longer creates a
    destination before a dry run. Backup records can now be inspected and full,
    unencrypted folder payloads hash-checked. Explicit-destination full folder
    backups now run through the shared service with a dry-run preflight.
    Selective folder/file restore and exact backup-ID selection now preserve
    unrelated target files. Read-only verify-all reports failed and omitted
    records explicitly. Snapshot pruning now has a read-only v1 preview and
    bounded mutation batches with remaining-work counts. Archive/encrypted
    creation and cross-project bulk mutations remain.
- [ ] `BUG-19002` `P1` Stop CLI watchers cleanly on cancellation and drain active work.
  - Scope: honor command cancellation during startup and idle waiting; detach
    Ctrl-C handlers; disable filesystem events and cancel/drain all debounce work
    before returning. Synchronize debounce cancellation with token-source disposal.
  - Acceptance: idle and pending-change sessions terminate with exit 130;
    superseded active work is drained; no snapshots occur after shutdown;
    concurrent trigger/cancel/completion does not access disposed token sources.
  - Tracking: [issue #700](https://github.com/ATAC-Helicopter/VaultSync/issues/700);
    implementation and regression evidence await release integration.
- [ ] `BUG-19003` `P1` Restrict CLI snapshot diffs to the selected project's history.
  - Scope: validate both explicit snapshot IDs against the selected project before
    reading file paths on grouped and legacy routes; return a stable structured
    error and retain nonzero legacy failure behavior.
  - Acceptance: foreign-project snapshot IDs cannot contribute paths or counts;
    valid same-project comparisons and legacy JSON remain compatible.
  - Tracking: [issue #716](https://github.com/ATAC-Helicopter/VaultSync/issues/716);
    implementation and regression evidence await release integration.
- [ ] `BUG-19004` `P1` Recheck staged CLI restore bytes before target replacement.
  - Scope: validate size and available SHA-256 hash after copying backup data to
    the temporary restore file, before atomically replacing the target.
  - Acceptance: changed or incomplete bytes cannot replace an existing target;
    temporary files are cleaned up on failure.
  - Tracking: [issue #717](https://github.com/ATAC-Helicopter/VaultSync/issues/717);
    implementation and regression evidence await release integration.
- [ ] `BUG-19005` `P1` Keep live CLI prune JSON parseable after deletion.
  - Scope: preserve one JSON document on legacy live and empty-history paths;
    keep quiet success silent and add bounded versioned prune results.
  - Acceptance: scripts can parse dry-run and live outcomes, including actual
    deletion and remaining counts, without human output mixed into stdout.
  - Tracking: [issue #718](https://github.com/ATAC-Helicopter/VaultSync/issues/718);
    implementation and regression evidence await release integration.
- [ ] `BUG-19006` `P1` Stop CLI watchers when a snapshot, mirror, verification, or filesystem cycle fails.
  - Scope: propagate startup and background cycle failures to the watcher session;
    report brief errors on stderr, keep details in the private log, disable events,
    and drain queued or active debounce work before returning a nonzero result.
  - Acceptance: a failed startup mirror returns exit 2 without quiet stdout;
    later cycle and filesystem watcher failures stop the session instead of
    silently continuing; cancellation retains exit 130.
  - Tracking: [issue #719](https://github.com/ATAC-Helicopter/VaultSync/issues/719);
    implementation and regression evidence await release integration.
- [ ] `BUG-19007` `P1` Keep watcher dry runs finite and read-only.
  - Scope: stop dry-run snapshot writes and persistent listening; return a finite
    plan without destination transfers, verification, database migration, or
    configuration-default writes. Related: VS-1974 / #671.
  - Acceptance: preview exits with unchanged database/configuration and no later
    watcher work; missing stores stay absent; v1 JSON describes intent and evidence
    limits without paths. Live JSON remains explicitly unsupported.
  - Progress: [#734](https://github.com/ATAC-Helicopter/VaultSync/issues/734),
    commit `5c01fa25` on `work/1.9-watch-preview`; fourteen preview cases and the
    accumulated 1,053 .NET tests pass locally. In progress until release integration.
  - Start: 2026-10-03; target: 2027-03-26; owner: Flavio Giacchetti / Team Work.

## 1.9.6 — Binary Source Control Foundation

**Evidence clarification:** VS-1983/1987/1990 distinguish stored object
integrity, clean-machine changeset materialization and optional build/app
validation. Matching hashes cannot establish that compiled binaries or
project-specific tools behave identically on all systems. BSC work remains
subject to its own architecture gate and must not delay earlier disk recovery.
See [recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


Binary Source Control enters the 1.9 family only after `VS-1981` and
`VS-1982` approve the repository and collaboration contracts. This release
targets a complete local/NAS mainline workflow before branching or offsite scale.

- [ ] `VS-1983` `P0` Build the immutable binary object store with
  content-defined chunking, repository-local deduplication, independently
  verifiable packs, rebuildable indexes, and bounded-memory streaming.
  _(Issue #705.)_
- [ ] `VS-1984` `P0` Build canonical file/tree objects, immutable changesets,
  tags, and compare-and-swap refs with atomic publication ordering.
  _(Issue #706.)_
- [ ] `VS-1985` `P0` Build workspace status, staging, check-in, sync, and
  safe checkout with dirty-workspace protection and cross-platform path checks.
  _(Issue #707.)_
- [ ] `VS-1986` `P0` Add binary lock rules, exclusive checkout, lock
  heartbeat, commit-time ownership checks, and explicit stale-lock takeover.
  _(Issue #708.)_
- [ ] `VS-1987` `P1` Add changeset/path history, read-only browse, exact
  restore, compare, tagging, and recovery evidence.
  _(Issue #709.)_
- [ ] `VS-1989` `P0` Add authenticated repository encryption, secure local
  credential use, and a portable recovery-key path.
  _(Issue #711.)_
- [ ] `VS-1990` `P0` Add repository verification, index rebuild, reachability
  analysis, quarantine, safe GC/repack, and emergency read-only recovery.
  _(Issue #712.)_
- [ ] `VS-1992` `P1` Integrate the BSC desktop and CLI foundation with clear
  Git coexistence guidance and no automatic mutation of `.git`.
  _(Issue #714.)_

### 1.9.6 stable release gate

- a repository can be created, reopened, and recovered without the original
  local application database;
- a second machine can attach a workspace, sync, lock, modify, check in, and
  restore earlier content through one guarded default ref;
- interrupted object/pack/index/tree/changeset writes cannot publish an
  incomplete changeset;
- guarded ref updates reject a stale base rather than overwriting newer work;
- dirty workspace paths are never silently overwritten by sync/checkout;
- exclusive locks cannot be silently stolen and stale takeover retains evidence;
- index/cache loss is rebuildable from authoritative repository data;
- full verification detects injected corruption;
- encrypted repositories are recoverable on a clean machine with documented
  authorized recovery material;
- GC/repack fault tests preserve every reachable changeset;
- Windows, macOS, Linux, and representative NAS/SMB workflows pass the stated
  qualification envelope.

If these gates are not met, BSC remains clearly labelled Preview and cannot
block the earlier Recovery Horizon releases.

## 1.9.7 — Binary Collaboration and Scale

**Evidence clarification:** VS-1988/1991/1993 record exact reconstructed
bytes and qualified multi-client/backend outcomes. A replicated or
auto-merged changeset is not proof of semantic correctness; binary conflicts,
missing objects, weak CAS and divergent tool versions remain explicit. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1988` `P1` Add branches and deterministic three-way path planning,
  auto-resolving only provably non-overlapping or byte-identical changes and
  requiring explicit resolution for overlapping binary edits.
  _(Issue #710.)_
- [ ] `VS-1991` `P1` Add sparse workspaces, verified local cache, resumable
  object transfer, and safe mirror/offsite replication where backend
  conditional-write semantics are sufficient.
  _(Issue #713.)_
- [ ] `VS-1993` `P0` Qualify BSC performance, cross-platform clean-machine
  recovery, multi-client NAS concurrency, large logical histories, corruption,
  interruption, maintenance, and fault injection.
  _(Issue #715.)_

### 1.9.7 stable release gate

- branch/ref operations never silently discard overlapping binary work;
- sparse and full workspaces reconstruct identical bytes for included paths;
- cache corruption causes re-fetch/reverification rather than trusted output;
- resumable transfer never publishes incomplete history;
- a mirror is reported protected only after all objects reachable from the
  selected changeset are durable and verifiable;
- large-history performance and memory budgets are enforced;
- repeated commit/verify/GC/repack cycles remain recoverable under forced
  termination and network loss.

## 1.9.8 — Stability and LTS Baseline

**Evidence clarification:** VS-1961–1963 validate versioned evidence
interpretation, portability/compatibility windows, migration/regression and
long-duration stale/unsupported handling across disk, portable, offsite and
BSC data. LTS support does not promise every historical application or build
runs correctly after restoration. See
[recovery evidence scope](docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).


- [ ] `VS-1961` `P0` Stabilize disk-image, offsite, portable-recovery, and
  Binary Source Control formats.
- [ ] `VS-1962` `P0` Complete long-duration, large-dataset, migration,
  filesystem, source-control, and fault-injection qualification.
- [ ] `VS-1963` `P1` Publish the supported compatibility window and LTS policy.

---

# Post-1.9 major-version decision

`2.0` is a candidate product family, not a promised release. Use `1.10` for
compatible extensions such as additional providers, filesystems, image formats,
automation, performance, or incremental interface improvements.

Use `2.0` only when VaultSync changes the authoritative unit users manage from
backup/recovery operations to resilience outcomes and that change creates an
intentional compatibility or migration boundary.

The [incremental modularity proposal](docs/POST_1.9_MODULARITY.md) describes
measurement and internal boundaries during 1.9, an optional module pilot for
1.10, and the separate Resilience migration gate.

### Independent platform maintenance gates (LTS ownership)

These migrations are isolated from the `1.8.8` patch so their runtime,
packaging, activation, test-discovery, and CI effects can be qualified without
destabilizing the maintenance release.

- [ ] `VS-1928` `P1` Migrate the Windows notification backend to the Windows
  App SDK while preserving the platform-neutral notification contract.
  - Scope: qualify packaged and unpackaged activation, single-instance routing,
    elevated-process fallback, install/update/uninstall behavior, and Windows
    runtime payload isolation from macOS and Linux builds.
  - Acceptance: supported Windows packages render and activate notifications;
    unsupported contexts retain an understandable in-app fallback; non-Windows
    builds and notification implementations remain unchanged; the legacy
    CommunityToolkit notification dependency is removed. _(Issue #586.)_
- [ ] `VS-1929` `P1` Migrate the repository test platform to xUnit v3 without
  reducing discovery, coverage, filtering, diagnostics, or OS coverage.
  - Scope: qualify fixture disposal, async lifetime, theory data, serialization,
    skips, timeouts, IDE discovery, `dotnet test`, coverage, SonarQube, CodeQL,
    and the selected VSTest or Microsoft Testing Platform contract.
  - Acceptance: reconciled test and coverage counts pass on Windows, macOS, and
    Linux; no xUnit v2 framework or incompatible runner remains; changed test
    semantics have regression coverage and contributor documentation.
    _(Issue #587.)_


## Candidate VaultSync 2 — Resilience

**Candidate family promise:** *Know what survives.*

Candidate product concepts:

- Protection Plans that state the failures and recovery outcomes a user needs;
- a Recovery Graph representing recovery-critical identities, dependencies,
  evidence, credentials, key references, devices, destinations, and sites;
- a user-facing Protection Map that exposes independence and single points of
  failure without pretending correlation is known when it is not;
- failure-scenario evaluation that distinguishes facts, measurements,
  simulations, inferences, user confirmations, stale evidence, and unsupported
  checks;
- a resilience-oriented `Protect`, `Timeline`, `Recover`, `Resilience`, and
  `Manage` information architecture;
- recovery orchestration and explicit, policy-controlled corrective actions.

### Required `2.0` approval evidence

Approve and allocate `2.0` work IDs only when all of the following are true:

1. Protection Plans and recovery dependencies have a reviewed persisted model.
2. The model drives real setup, readiness, and recovery decisions rather than
   serving only as a dashboard visualization.
3. User validation shows outcome-based setup improves understanding or recovery
   decisions over job-centered setup.
4. Repository, configuration, CLI, automation, deep-link, update, and interface
   compatibility impacts are inventoried.
5. Required migrations, rollback behavior, emergency read-only access, and
   repository read compatibility are specified and tested.
6. The legacy shell is removed only after functional, localization,
   accessibility, theme, narrow-layout, and state-preservation parity.
7. The release has measurable success criteria, including recovery success,
   false-ready rate, evidence freshness, and time to identify a decisive gap.

Until those gates pass, Resilience ideas remain candidate backlog and must not
receive release dates, public delivery promises, or execution IDs.

---

# Candidate backlog

These items are not assigned to a release until their contracts are approved:

- `VS-1801` full repository backup mode including `.git` (tracked by #296);
- additional object-storage and WebDAV providers;
- `VS-1971` optional shared/team vault workflows with explicit ownership,
  access, conflict, and audit contracts;
- enterprise deployment and centralized administration;
- universal boot media or guaranteed cross-hardware bare-metal recovery;
- self-healing protection under explicit user policy;
- storage and recovery forecasting based on measured local evidence;
- destructive-change resilience without opaque ransomware claims;
- multi-step recovery orchestration;
- local-first device resilience summaries;
- historical resilience simulation with fact/inference separation.

# Roadmap governance

- `ROADMAP.md` is the only canonical planning document.
- `CHANGELOG.md` records shipped behavior, not future promises.
- `docs/WHATS_NEW.md` explains the active release in user-facing language.
- GitHub milestones define release gates.
- GitHub Project 7 mirrors roadmap execution state.
- A release branch and draft PR contain only work for that release.
- Stable history is never rewritten to make a release branch appear cleaner.
- Scope changes must update this file, the owning issue, milestone, project
  fields, and draft PR description together.

Repository tracking rollout (2026-10-07): VS-1980/#673 adopts the helper from #759/#758 on active preparation heads. Release ownership, approval gates and sole PRs remain authoritative; see [workflow](docs/WORK_TRACKING.md).

VS-1910/#501 progress (2026-10-07): the pure typed-route/legacy adapter prototype covers all eight existing page keys and explicit refusal/fallback behavior. Live navigation and persistence remain unchanged; coordinator, identity, architecture and platform parity review are open.

VS-1918/#575 progress (2026-10-09): qualification rejects duplicate/conflicting JSON keys, non-finite/non-UTF-8 input and evidence growth beyond bounded reads. Positive and refusal regression fixtures are synthetic; engine approval and actual five-stage recovery remain open.

VS-1919/#576 progress (2026-10-09): a read-only in-memory observation classifier binds subject, generation and scope, retaining execution result separately from freshness and measurement basis. Existing recovery confidence now treats future verification/drill timestamps as stale. Stable schemas, dependency evaluation, producer trust and measured recovery qualification remain open; see the [development evidence](docs/release-evidence/1.9-prototypes-2026-10-09.md).

VS-1980/#673 validation portability (2026-10-12): preserve LF bytes for the hash-bound imported planning source and make mocked Unix process cleanup available in Windows updater fixtures. Artifact path/hash refusals remain tested; the separate symlink-escape case reports a skip only when Windows denies symlink creation. These are contributor checks, not installed-upgrade or disk-recovery qualification.

VS-1980/#673 changelog standard (2026-10-12): AGENTS.md and CONTRIBUTING.md require one short outcome per entry, aiming for 8–14 words with the existing 22-word ceiling. Consecutive entries have no blank or whitespace-only separators; release/category spacing remains. Validation rejects separated entries in current and historical sections. The shared standard applies to all nine owning preparation PRs without importing sibling features.

BUG-19012/#751 progress (2026-10-09): read-only REA inspection binds the installed stable SkiaSharp artifact and its font-manager P/Invoke declaration; retained evidence does not establish native resolution, the hang cause or 1.9.0 runtime qualification.

Signing standard delivery (2026-10-13): the shared rule is committed and pushed
to all nine sole preparation PRs, with each real release's metadata preserved
and its required CLI Release checks passed. See [per-head signing evidence](docs/release-evidence/1.9-signing-2026-10-13.md).
Current tests, historical signatures and pending publication gates remain separate.

Localization delivery (2026-10-13): all nine sole preparation PRs have the shared
rule and validated existing-desktop repairs, retaining release ownership and
metadata. Locale-only changes invalidate reused packages. See
[per-head localization evidence](docs/release-evidence/1.9-localization-2026-10-13.md); native translation/rendering and
release qualification remain separate.
