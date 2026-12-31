# VaultSync Documentation Map

Use this page as the primary index for all project documentation.

## Start Here
- Product overview: [README](../README.md)
- Documentation hub: [DOCUMENTATION](../DOCUMENTATION.md)
- [Media and community kit](MEDIA_KIT.md)
- Wiki home: [VaultSync Wiki](wiki/Home.md)
- Help page (in-app target): [Help](HELP.md)

![VaultSync dashboard](images/Dashboard.png)

## Planning and Release
- Roadmap: [ROADMAP](../ROADMAP.md)
- Recovery Horizon sequencing and post-1.9 decision gates:
  [Recovery Horizon strategy](RECOVERY_HORIZON_STRATEGY.md)
- Recovery evidence, semantic limitations, supported-profile qualification,
  and optional VM/manual/app-check modes:
  [Recovery evidence scope (1.9)](RECOVERY_EVIDENCE_SCOPE_1.9.md)

- Changelog: [CHANGELOG](../CHANGELOG.md)
- Current release highlights: [What's New](WHATS_NEW.md)
- 1.9 CLI structured project inspection: [output contract](CLI_OUTPUT.md)
- 1.9 CLI command and behavior audit: [CLI rework](CLI_REWORK.md)
- 1.9.0 disk/boot foundation: [release contract](RELEASE_1.9.0.md)
- Disk Recovery in the desktop app and offline environment: [recovery workflow](RECOVERY_USER_JOURNEY_1.9.md)
- 1.9 desktop route and migration review: [route architecture](ROUTE_ARCHITECTURE_1.9.md)
- Optional technical diagnostics: [consent, exact fields and reception](PRODUCT_DIAGNOSTICS.md)
- 1.9.0 image-format and compatibility review: [disk-image draft](DISK_IMAGE_FORMAT_1.9.md)
- 1.9.0 read-only worker transport and integration limits: [development contract](DISK_WORKER_1.9.md)
- 1.9.0 internal restore journal and interruption evidence: [journal contract](RAW_RESTORE_JOURNAL_1.9.md)
- 1.9.0 internal exclusive restore target acquisition: [native contract](LINUX_RAW_RESTORE_OPEN_1.9.md)
- 1.9.0 isolated image reader and syscall policy: [worker contract](IMAGE_INSPECTION_WORKER_1.9.md)
- 1.9.0 reader-first sealed staging and byte-only consumers: [staging contract](RAW_IMAGE_STAGING_1.9.md)
- 1.9.0 architecture/workflow progress: [October 4 evidence](release-evidence/1.9-work-2026-10-04.md)
- 1.9 accumulated local validation: [October 3 audit](release-evidence/1.9-audit-2026-10-03.md)
- GitHub/wiki/Project and historical closeout: [October 3 tracking](release-evidence/1.9-tracking-2026-10-03.md)
- 1.8.9 bug fixes and UI polish: [1.8.9 release review](RELEASE_1.8.9.md)
- 1.8.10 maintenance candidate and release qualification:
  [1.8.10 release contract](RELEASE_1.8.10.md)
- Reproducible release performance profile: [performance benchmarks](PERFORMANCE_BENCHMARKS.md)
- ZIP tuning and staged compression research: [compression evolution](COMPRESSION_EVOLUTION.md)
- Release process: [Releasing](RELEASING.md)
- Embedded runtime servicing: [runtime security](RUNTIME_SECURITY.md)
- Canonical direct-download manifest schema:
  [release manifest v1](schemas/release-manifest-v1.schema.json)
- Updater and patch assets: [Updater](UPDATER.md)
- Future repository-owner migration: [Organization transfer](ORGANIZATION_TRANSFER.md)
- Microsoft Store planning and packaging notes: [Microsoft Store](MICROSOFT_STORE.md)
- Microsoft Store submission checklist: [Store submission checklist](MICROSOFT_STORE_SUBMISSION_CHECKLIST.md)
- Download stats snapshots: [Download stats](DOWNLOAD_STATS.md)

## Community and Support
- Discord channels, safety and support routing: [Community and Support](COMMUNITY.md)
- Published-release webhook operations: [Discord release notifications](discord-release-notifications.md)
- Bug reporting: [Reporting Bugs](wiki/Reporting-Bugs.md)

## Contribution and Governance
- Consolidated contributor review, merge, Project, security, and efficient CI:
  [Engineering workflow](ENGINEERING_WORKFLOW.md)
- Contributing: [CONTRIBUTING](../CONTRIBUTING.md)
- Repository task routing and role limits: [routing contract](CODEX_ROUTING.md)
- Local validation storage and cleanup: [workspace lifecycle](VALIDATION_WORKSPACES.md)
- Security policy: [SECURITY](../SECURITY.md)
- Privacy overview: [Privacy](PRIVACY.md)
- Crash reporting and user control: [Crash reporting](CRASH_REPORTING.md)
- Disaster recovery drills and 3-2-1 advisor: [Disaster recovery](DISASTER_RECOVERY.md)
- Native recoverability engine and ProofRestore provenance: [Recoverability engine](RECOVERABILITY_ENGINE.md)
- Repository formats, compatibility, and emergency inspection:
  [Repository formats](REPOSITORY_FORMATS.md)
- Cross-machine threat model and safety contract:
  [Cross-machine safety](CROSS_MACHINE_SAFETY.md)
- Code of Conduct: [CODE_OF_CONDUCT](../CODE_OF_CONDUCT.md)
- SonarQube Cloud setup: [SonarQube](SONARQUBE.md)

## User Guides (Wiki)
- [1.9 development status and PR stack](wiki/Development-Status.md)
- [Development CLI workflows](wiki/CLI-Development.md)
- [Quick start](wiki/Quick-Start.md)
- [Guided app tour](wiki/Guided-Tour.md)
- [Installation](wiki/Installation.md)
- [Settings reference](wiki/Settings-Reference.md)
- [Backups overview](wiki/Backups.md)
- [Backup pipeline](wiki/Backup-Pipeline.md)
- [Backup encryption](wiki/Encryption.md)
- [Destinations](wiki/Destinations.md)
- [Metadata sync](wiki/Metadata-Sync.md)
- [Network shares](wiki/Network-Shares.md)
- [Snapshots](wiki/Snapshots.md)
- [Recovery](wiki/Recovery.md)
- [Configuration](wiki/Configuration.md)
- [Tray](wiki/Tray.md)
- [Updates](wiki/Updates.md)
- [Troubleshooting](wiki/Troubleshooting.md)
- [FAQ](wiki/FAQ.md)
- [Reporting bugs](wiki/Reporting-Bugs.md)

## Metadata Sync Scope
- Carries portable metadata such as project settings, snapshot summaries, backup history fields, tombstones, and non-secret encryption descriptors.
- Does not carry backup payload contents, plaintext secrets, or the full local app configuration.
- Contract details and regression coverage live in `DOCUMENTATION.md` and `tests/VaultSync.Core.Tests/MetadataSyncTests.cs`.

## Localization Operations
- UI strings live in `Localization/strings.en.json`.
- Missing-key checks and translator context should be regenerated before localization sweeps.
- When UI text changes, update:
  - `Localization/strings.en.json`
  - user-facing docs that mention the label or feature
  - `CHANGELOG.md` and `docs/WHATS_NEW.md` when behavior changed

## Maintenance Notes
- When behavior changes, update both:
  - feature and usage docs (`docs/wiki/*`, `docs/HELP.md`)
  - release notes (`CHANGELOG.md`, `docs/WHATS_NEW.md`)
- Keep IDs and naming aligned with `CONTRIBUTING.md`.

- [Complete 1.9 family alignment](RELEASE_FAMILY_1.9.md): branch ownership, immutable ID crosswalk and stable gates.

- [Recovery identity/evidence review draft](RECOVERY_IDENTITIES_1.9.md) — VS-1919; schema, evaluator and approval remain open.

- [Imaging engine ADR and qualification procedure](adr/001-imaging-engine-1.9.md) — VS-1918 proposed decision; zero qualified profiles.

- UI text and translation requirements: [localization contract](LOCALIZATION.md).
