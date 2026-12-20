# Incremental modularity after 1.9

This proposal builds on the [Recovery Horizon strategy](RECOVERY_HORIZON_STRATEGY.md)
and the [major-version decision](../ROADMAP.md#post-19-major-version-decision).
The stages are candidates for review. Each stage can stop at its own delivery
boundary while the existing product continues to work.

## Development and delivery

| Stage | Development | Delivery and exit evidence |
|---|---|---|
| 1.9.0 | Resolve release defects and establish a repeatable baseline for the desktop, tray and recovery workloads. | Qualify the current candidate through the existing release gates. Capture package, platform, workload and environment alongside each measurement. |
| 1.9.1–1.9.5 | Document internal boundaries as Clone Explorer, Portable Recovery, Offsite and assurance flows exercise them. Start with one read-only inspection contract and reusable fixtures. | Each patch delivers its planned user-facing work. Compare implementations internally on identical inputs and expected results. |
| 1.9.6–1.9.8 | Build on the BSC and LTS qualification work with historical restore fixtures, a supported-version matrix and emergency access documentation. | The LTS baseline demonstrates compatibility and rollback by restoring representative backups with the supported readers. |
| 1.10 candidate | Pilot one optional first-party module. A read-only recovery-evidence exporter can receive structured evidence from the core and prove module lifecycle behavior. | Start with a manual opt-in beta. Expand availability after install, update, removal, failure isolation and rollback are demonstrated on supported packages. |
| After the pilot | Exercise the same contract with a second first-party module before stabilizing an SDK. | Consider a curated catalog after compatibility checks, signing, permission grants, revocation and support ownership are exercised. Evaluate community distribution and hosting then. |
| 2.0 candidate | Preview Protection Map and scenario evaluation over existing jobs. Validate whether Protection Plans should become authoritative and the Recovery Graph should drive setup, readiness and recovery. | Advance from a reversible preview to a migration beta only with tested rollback, historical recovery, emergency access and functional and accessibility parity. |

## Core and module boundaries

The core owns repository and recovery formats, the catalog, verification,
retention, credentials, writes and restoration. Desktop, CLI and recovery
media use the corresponding application contracts. The first modules accept
explicit inputs and return validated results. Recovery remains available from
the core when an optional module is missing, incompatible or disabled.

Keep the first pilot, its fixtures and compatibility tests in the main
repository. Independent delivery can later use versioned, signed packages
with explicit host compatibility and a tested update and rollback path.
Consider Git submodules only when a source dependency needs to be pinned
independently. User updates use the published package.

External modules need process isolation, host-mediated and revocable
capabilities, resource limits and a versioned protocol. A separate process
isolates crashes; filesystem and network restrictions require a containment
mechanism qualified on each supported platform. Exercise uninstall, revocation
and an offline recovery path before opening the catalog.

## Engine experiment

Use the current .NET implementation as the reference. Measure the desktop
and tray separately from engine work and child processes. For tray sessions,
record total process-group PSS where available, CPU time and wakeups after
warm-up and repeated show/hide cycles. For the engine, use small and large
trees across local, USB and network destinations. Record throughput, p95
latency, peak memory, startup/IPC costs, cancellation and package size with
consistent settings and comparable workloads.

First profile and optimize the .NET path. If a substantial cost remains in a
specific core operation, prototype a single read-only Rust worker, such as a
catalog inspection worker, and compare it with the optimized .NET path. C
remains an integration option where an existing maintained component requires
it. Agree on the benefit and resource budgets before the experiment. Require
equivalent results on current and historical fixtures, equivalent failure
semantics, and a repeatable improvement after IPC and packaging costs before
enabling a worker in opt-in beta.

Changes to recovery formats, persisted authority or write access need their
own compatibility and qualification evidence. The [Resilience decision
criteria](RECOVERY_HORIZON_STRATEGY.md#110-versus-20) govern when 2.0 work
becomes eligible for execution tracking.
