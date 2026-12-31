# Recovery

Recovery answers a harder question than “did the backup finish?”: can VaultSync still find, open, and validate the stored recovery point?

![Recovery readiness overview with coverage and project status](../images/Recovery_Readiness.png)

## Run a recovery drill

1. Open **Recovery**.
2. Find the project you want to check.
3. Select **Run drill**.
4. Expand the result to review every check and any suggested action.

The drill is read-only. It does not restore files into the project or change the backup.

![Expanded recovery drill evidence for a passing restore point](../images/Recovery_Drill.png)

For an available folder or ZIP recovery point, VaultSync checks:

- project, backup, and snapshot linkage;
- destination and payload reachability;
- a bounded inventory of stored files;
- expected file count when complete metadata is available;
- up to 5,000 files and 2 GiB against recorded size and SHA-256 values;
- a read-only restore plan for identical files, overwrites, and newer destination conflicts.

## Understand the result

- **Passed:** every check that could run succeeded.
- **Attention:** the point is present, but a limitation or warning needs review.
- **Failed:** at least one required check failed; use the evidence action to investigate.

Encrypted recovery points remain limited unless unlocked. VaultSync does not request or retain an encryption password just to improve a readiness score.

A passing drill proves only the checks that ran. Periodically perform a real restore for important data.

## Review 3-2-1 coverage

The advisor measures:

- three copies, including the live project;
- two distinct storage media;
- one reachable destination explicitly marked as offsite.

VaultSync never guesses physical location from a path, hostname, mount, or protocol. Enable **Count as offsite copy** in destination settings only when you know the storage is physically elsewhere.

## Protect important points

Protected points are excluded from automatic retention cleanup. VaultSync can recommend a point after a release label, large deletion, high churn, or when no recent protected baseline exists, but it never protects one automatically.

Automatic retention also preserves the newest point with a passing byte-level proof. This safety floor moves when a newer point passes and is separate from manual protection.

## Export a report

Select **Export evidence package** to write a ZIP under
`Documents/VaultSync/Exports/Recovery`. It contains a readable Markdown report,
a versioned JSON record, a manifest, and `SHA256SUMS`. The package includes
readiness, coverage, 3-2-1 status, recommendations, drill history, build
identity, pseudonymous repository identity, encryption evidence, freshness, and
bounded evidence. Raw local
paths are redacted and backup payloads or credentials are never included. It
remains local until you choose to share it, and standard SHA-256 tooling can
verify its contents without VaultSync.

### Planned portable and offsite recovery

The current recovery drills and evidence exports do **not** provide a
standalone no-install restore utility or native S3 Object Lock support.
The roadmap places independent clean-machine recovery in **1.9.2** and
qualified offsite recovery in **1.9.3**. Both must prove actual restoration
without the original local database, rather than rely on metadata presence
or an immutability setting. See [the planned qualification contract](../RECOVERY_PORTABILITY_AND_OBJECT_LOCK.md).

Technical details:

- [Disaster recovery](../DISASTER_RECOVERY.md)
- [Recoverability engine](../RECOVERABILITY_ENGINE.md)
- [Privacy](../PRIVACY.md)


## Offline system-disk recovery in the 1.9.0 beta program

| Source system | Measured scope |
| --- | --- |
| Linux | Virtual GPT/UEFI disk, ext4, 512-byte logical sectors |
| Windows | Virtual GPT/UEFI disk, NTFS, 512-byte logical sectors |
| macOS Intel | A QEMU lab restored and booted a virtual disk. VaultSync APFS system recovery remains in development. |
| macOS Apple Silicon | The December lab verified a restored APFS data image and cold-booted a separate restored Ventura guest. VaultSync APFS system recovery remains in development. |

The measured Linux and Windows profiles use a separate Linux x64 boot
environment, with Secure Boot off and unencrypted offline source disks.
Physical hardware and 4096-byte logical-sector profiles require their own
qualification. See the [support matrix](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/release/disk-support-1.9.0.json).
The [Apple Silicon lab](https://fglabs.dev/devlog/vaultsync-190-apple-silicon-recovery-tests)
used macOS tools and a local APFS clone. The Intel and Apple Silicon lab results
cover their respective virtual workflows.

On Linux x64, **Recovery → Disk Recovery** verifies exported image contents
and partition layout. Linux and Windows x64 can write a trusted prebuilt
recovery USB image. Boot the separate environment to capture a system disk
or open the graphical restore wizard. It displays the target, requires
physical confirmation and reads the restored bytes back. A separately staged
headless mode also uses the offline host. The desktop `vaultsync restore`
command restores recorded folder backups. The final recovery medium still
needs to be built and qualified for distribution. See the
[recovery workflow](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/RECOVERY_USER_JOURNEY_1.9.md).

### What verification cannot guarantee

A `Passed` file recovery drill checks stored file bytes and the safe
restore plan within documented limits; it does **not** reinstall, boot or
exercise an operating system. Even an independently booted 1.9 development
image does not automatically prove database/application consistency, external
account access, compatible drivers or future machine portability. Those checks
need separately named procedures and measured results. See
[recovery evidence levels and limitations](https://github.com/ATAC-Helicopter/VaultSync/blob/work/1.9-roadmap-realignment/docs/RECOVERY_EVIDENCE_SCOPE_1.9.md).
