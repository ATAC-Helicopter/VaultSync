# Recovery Horizon and Resilience Strategy

This is a maintainer planning document. [`ROADMAP.md`](../ROADMAP.md) remains
the canonical source for approved scope, identifiers, priority, release status,
and delivery state. Candidate concepts here are not public delivery promises.

## Decision summary

VaultSync keeps the following product progression:

| Family | Product role | Governing question |
|---|---|---|
| `1.8` Chronicle | Explain and prove file/project recovery | What was protected, what changed, and what can be recovered? |
| `1.9` Recovery Horizon | Expand recovery to installation, disk, and machine loss | Can recovery proceed when the original installation or operating system is unavailable? |
| `2.0` candidate Resilience | Manage recovery outcomes and failure independence | What failures can the protection strategy survive? |

The proposal supplied on 2026-08-25 is accepted as strategic input with these
corrections:

- `1.8.8` is the shipped stabilization release; it receives no duplicate
  clean-machine item and no reused identifier.
- `VS-1885` remains release-automation static-analysis work.
- `VS-1917` through `VS-1919` cover architecture prerequisites that were
  missing from the canonical plan; `VS-1928` and `VS-1929` isolate the Windows
  notification and test-platform migrations from the 1.8 maintenance line.
- Portable Recovery moves before Offsite Protection, but existing `VS-192x`
  and `VS-193x` identifiers are not renumbered.
- `2.0` remains a gated candidate. A complete visual redesign by itself does
  not justify a major version.

## Ordered delivery model

### 1.8.8 — qualify Chronicle

Shipped on 2026-09-02. Clean-machine recovery was qualified as part of
`VS-1882`; repository compatibility fixtures, scale envelopes, and architecture
documentation are evidence within the existing `VS-1823`, `VS-1882`,
`VS-1883`, and `VS-1884` gates unless a discovered defect requires a new
`BUG-18xxx` item.

No disk imaging, provider integration, Protection Plan, or Recovery Graph
implementation enters `1.8.8`.

### 1.8.9 — bug fixes and everyday polish

The maintenance patch shipped on 2026-09-16 as v1.8.9 and preserves UI state, improves theme readability,
and closes confirmed workflow regressions. See the
[1.8.9 release contract](RELEASE_1.8.9.md). No disk-recovery features enter this patch.

### 1.9 kickoff and CLI program

Planning and architecture started on 2026-09-18 on `release/1.9.0` into `Dev`.
The existing 1.9.0 milestone target remains 2027-03-26 and the family horizon
remains 2027-09-24. See [the kickoff contract](RELEASE_1.9.0.md).

The 2026-10-03 full-roadmap alignment moves the implemented CLI command/behavior
and automation cohort (VS-1972–1975) to 1.9.5. Discovery/completion and legacy
handbook work stay in 1.9.1 (VS-1977/1978); independent recovery follows in 1.9.2
(VS-1976). Reporting, hooks, stable parity and final qualification remain in
1.9.5 (VS-1953/1955/1956/1979). Independent safety fixes can be backported.
See [complete family ownership and ID crosswalk](RELEASE_FAMILY_1.9.md).
New work does not reuse those existing identifiers. VS-1980 owns kickoff tracking.

### 1.9 architecture approval

The first 1.9 work is decision-making and risk reduction:

1. Define the 1.9 information architecture and migration map (`VS-1910`).
2. Define the versioned disk-image format (`VS-1917`).
3. Approve the imaging-engine strategy and supported-system matrix (`VS-1918`).
4. Define shared recovery identities, dependencies, failure domains, and
   evidence provenance (`VS-1919`).
5. Qualify the Windows App SDK notification migration (`VS-1928`) and xUnit v3
   test-platform migration (`VS-1929`) independently of product features.
6. Prototype the smallest complete image and independent-recovery paths before
   committing stable support claims.

Architecture work may result in scope reduction, a technology preview, or a
release re-sequence. That is a valid result when the evidence does not support
the original plan.

The [VS-1910 route architecture draft](ROUTE_ARCHITECTURE_1.9.md) records the
current shell inventory, proposed route/state boundary, and migration gates for
review. The route API and replacement parity remain unapproved.

The [VS-1917 disk-image format draft](DISK_IMAGE_FORMAT_1.9.md) records coverage,
integrity, checkpoint/completion, compatibility and independent-reader invariants.
Serialization, engine alignment and permanent fixtures remain pending joint
review with VS-1918/VS-1919; no stable format or disk implementation is approved.

### 1.9 delivery sequence

| Order | Release | Outcome | Promotion condition |
|---:|---|---|---|
| 1 | `1.9.0` | Disk and bootable recovery foundation | Complete create, validate, boot, restore, and validate loop on the supported matrix |
| 2 | `1.9.1` | Clone Explorer | Read-only inspection and extraction without weakening image integrity |
| 3 | `1.9.2` | Portable Recovery | Clean-machine recovery without the original application database |
| 4 | `1.9.3` | Offsite Protection | Remote data is resumable, verifiable, cost-explainable, and independently recoverable |
| 5 | `1.9.4` | Unified Recovery Experience | Replacement workflows meet parity before legacy removal |
| 6 | `1.9.5` | Continuous Recovery Assurance | VaultSync explains when evidence becomes stale or invalid |
| 7 | `1.9.6` | Binary Source Control Foundation | Local/NAS binary history, locking, exact recovery, verification, and maintenance meet the BSC stable gate |
| 8 | `1.9.7` | Binary Collaboration and Scale | Branch/conflict, sparse workspace, resumable transfer, replication, and scale qualification pass |
| 9 | `1.9.8` | Stability and LTS Baseline | Recovery and BSC formats, migrations, long-duration behavior, and support windows are durable |

If the complete disk-recovery loop cannot meet the stable gate, disk imaging
must remain a clearly labelled preview and cannot block portable project/file
recovery from advancing.


### Binary Source Control track

Binary Source Control is a later 1.9 program and does not redefine the
Recovery Horizon promotion order above it. The feature is intentionally
sequenced after the core recovery, offsite, and assurance foundations so it
cannot turn disk/boot recovery into a prerequisite-free source-control rewrite.

The architecture gate is `VS-1981` plus `VS-1982`. Canonical history uses
immutable content-addressed objects and content-defined chunk reuse rather than
unbounded binary-delta chains. File/path locks are separate from the short
repository writer lease, and ref publication uses compare-and-swap against the
expected head.

`1.9.6` targets the complete local/NAS default-line workflow. `1.9.7` adds
branches, explicit binary conflict resolution, sparse workspaces, resumable
transfer, replication, and the final large-history qualification. The previous
Stability/LTS release moves to `1.9.8` without renumbering `VS-1961` through
`VS-1963`.

If BSC cannot meet its clean-machine recovery, concurrency, corruption,
interruption, GC/repack, encryption, or performance gates, it remains Preview.
That outcome does not prevent earlier 1.9 recovery releases from becoming
Stable.

The maintained technical contract is
[`BINARY_SOURCE_CONTROL_STRATEGY.md`](BINARY_SOURCE_CONTROL_STRATEGY.md).

## Evidence semantics and bounded assurance — 2026-11-11

Community review challenged the idea that an intact backup or independently
booted system establishes the semantic validity of every recovered
application. The limitation is accepted explicitly: software/data may require
specific runtime versions, consistency protocols, devices, keys, external
services or user-defined checks. The general problem cannot be solved by a
universal checker or a reproducible build. VaultSync must instead publish
**named observations with bounded claims**, not an undifferentiated
"everything recoverable" verdict.

[The cross-release evidence contract](RECOVERY_EVIDENCE_SCOPE_1.9.md)
specifies measured payload integrity, independently observed restore/read-back,
target-only cold boot, explicitly named application probes and failure-domain
assessments as independent records. Time, environment, tool identity and
applicability remain visible. Never conflate "not tested" and "failed";
neither is "passed".

Apply this by release: 1.9.0 retains its existing Linux-first beta gate and
independently qualified VM/physical profiles; 1.9.1 inspects bytes without
executing recovered software; 1.9.2 proves independent portable recovery;
1.9.3 qualifies remote retrieval and clean-machine restore; 1.9.4 exposes the
evidence scopes in the UI; 1.9.5 owns opt-in bounded recurring tests and
optional isolated app probes; 1.9.6–1.9.7 apply the distinction to BSC object
integrity, materialization and collaboration; 1.9.8 validates versioned
evidence/LTS compatibility. None of these principles expands a shipped
profile or relaxes existing security/coverage/release qualification.

## Architecture questions that must be answered

### Imaging and recovery environment

- Which engine is built, integrated, or invoked, and under what license?
- Which operations require elevated privileges, and how are they isolated?
- Which operating systems, filesystems, partition tables, encryption schemes,
  live-capture mechanisms, Secure Boot configurations, drivers, and hardware
  are supported?
- How are image creation, incomplete state, resumption, validation, boot,
  restore, and post-restore validation represented?
- How are recovery media built, signed, updated, expired, and used offline?

### Compatibility and migration

- Which repository, image, configuration, CLI, automation, and deep-link
  versions remain readable or writable?
- What fails read-only, what may migrate, and what must never mutate an unknown
  future format?
- How does rollback work after a schema or product-model migration?
- What emergency recovery remains available when the current application
  cannot start?

### Security and failure independence

- What happens when the source is compromised or destructive changes have
  already propagated?
- Which paths share a device, site, account, provider, credential, key, or
  control-plane failure domain?
- How are immutable copies, credential loss, key loss, provider loss, and
  recovery-media loss represented without exporting secrets?
- Which claims are measured, simulated, inferred, user-confirmed, stale,
  missing, or unsupported?

### Operational viability

- What are the qualification dataset sizes, durations, fault injections, and
  representative machines?
- What restore-success, false-ready, evidence-age, and recovery-time thresholds
  block promotion?
- What are the provider storage, request, retrieval, and egress implications?
- What is the support and LTS burden for every added engine, format, provider,
  platform, and recovery environment?

## Issue-ready 1.9 architecture entries

These entries are ready to mirror into GitHub issues and Project 7. Their full
scope and acceptance text is canonical in `ROADMAP.md`; issue bodies should add
only implementation notes, dependencies, and evidence links.

| ID | Issue | Title | Priority | Area | Milestone | Start | Target | Status |
|---|---:|---|---:|---|---|---|---|---|
| `VS-1910` | `#501` | Define the 1.9 information architecture and migration map | P0 | UI | `1.9.0` | 2026-07-27 | 2027-03-26 | In progress |
| `VS-1917` | `#574` | Define the versioned disk-image format and compatibility contract | P0 | Core | `1.9.0` | 2026-08-25 | 2027-03-26 | In progress |
| `VS-1918` | `#575` | Approve the imaging-engine strategy and supported-system matrix | P0 | Core | `1.9.0` | 2026-08-25 | 2027-03-26 | In progress |
| `VS-1919` | `#576` | Define recovery identities, dependencies, failure domains, and evidence provenance | P0 | Core | `1.9.0` | 2026-08-25 | 2027-03-26 | In progress |

Common issue metadata:

- assignee: `ATAC-Helicopter`;
- labels: `kind:vs`, `roadmap`, `Feature`, `priority:p0`, `release:1.9.x`,
  `release:1.9.0`, the matching area label, and the current status label;
- Project: `ATAC-Helicopter` Project 7;
- Owner: `Flavio Giacchetti`;
- Team: `Work`;
- Release: `1.9.x`;
- Repository target: `ATAC-Helicopter/VaultSync`;
- Work labels: the exact issue labels relevant to the entry;
- no Completed on value while Todo.

Dependencies:

- all four entries depend on the `1.8.8` release qualification;
- `VS-1904` through `VS-1909` depend on `VS-1917` and `VS-1918`;
- `VS-1908`, portable recovery, offsite recovery, and later resilience work
  depend on the shared semantics established by `VS-1919`;
- `VS-1910` may proceed as research, but legacy workflow removal remains
  prohibited until replacement parity is proven.

## Candidate Resilience model

The candidate unit of configuration is a Protection Plan: the recovery outcomes
and failure scenarios the user requires. The plan may refer to projects, disk
images, destinations, schedules, retention, verification, drills, credentials,
keys, recovery media, devices, sites, and recovery tools.

The internal Recovery Graph represents those dependencies. The Protection Map
is a user-facing view of the graph. Failure-scenario evaluation removes selected
nodes or failure domains and reports the remaining evidence-backed recovery
paths.

These three concepts must share one model. Separate dashboard calculations,
decorative topology, or recommendations that cannot show their evidence do not
satisfy the candidate product contract.

## `1.10` versus `2.0`

See the [incremental modularity proposal](POST_1.9_MODULARITY.md) for the
development and delivery sequence behind the compatibility decision.

Use `1.10` when work is compatible and evolutionary:

- more providers, filesystems, image formats, or automation;
- performance and maintainability improvements;
- optional resilience previews that do not replace the authoritative job model;
- interface improvements that preserve supported contracts.

Consider `2.0` only when:

- Protection Plans become authoritative persisted configuration;
- Recovery Graph semantics drive setup, readiness, and recovery;
- user validation supports the outcome-oriented model;
- a real configuration, automation, or interaction migration is necessary;
- migration, rollback, emergency access, and repository compatibility are
  specified and qualified;
- the replacement interface has complete functional and accessibility parity;
- measurable release criteria prevent false resilience claims.

Do not allocate `VS-20xx` identifiers, create a `2.0` milestone, or publish a
date until this decision gate is approved.

## Candidate backlog after 1.9

Keep these as concepts rather than execution issues until their contracts and
dependencies are understood:

- policy-controlled self-healing protection;
- measured storage and recovery forecasting;
- destructive-change resilience without opaque ransomware classification;
- multi-source recovery orchestration;
- local-first device resilience;
- historical resilience simulation;
- optional shared or team vaults with explicit ownership and audit contracts;
- additional storage providers driven by recovery outcomes rather than parity.

## Project-entry checklist

Before adding any new execution item to Project 7:

1. Confirm the identifier is unused and sequential within its family.
2. Put the canonical scope and acceptance criteria in `ROADMAP.md`.
3. Create an issue only when the item is execution-ready; otherwise retain a
   candidate concept without an execution ID or delivery date.
4. Assign milestone, labels, assignee, Owner, Team, Release, Area, Priority,
   Start date, and Target date.
5. Leave Completed on empty until traceable close, merge, or release evidence
   exists.
6. Add dependency and qualification evidence links.
7. Run `pwsh scripts/sync_project_descriptions.ps1 -ProjectNumber 7 -DryRun`.
8. Reject synchronization if an ID, required date, milestone, or ownership
   source cannot be resolved.
