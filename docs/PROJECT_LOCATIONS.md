# Project locations

In **Settings → General**, use **Add location** to select one or more folders. Each location contains project folders one level below it. Edit names or paths, move rows up, toggle discovery, or choose an optional default. **Refresh** checks enabled locations. **Save** commits the list. **Cancel** reloads the last saved revision.

In **Projects**, refresh and search by location name or path. The first path in discovery order wins for aliases. A registered project keeps its original path. Same-name candidates receive distinct suggested labels such as `Game` and `Game (2)`. Use `add-project` for a custom label. Disabling or removing a location only changes discovery. Registered projects, their schedules, files and history remain in place.

## Changing a source

Select a registered project and choose **Change source folder**. Check the old and new paths before saving. This changes the registration in place and requests a fresh scan and rehash. It does not copy files. An active source lease blocks relocation. Imported history without a trusted local mapping stays unlinked. Choose its source explicitly or restore to a sandbox. If a volume was replaced, check its contents before confirming its location again.

## CLI

```sh
vaultsync roots add /mnt/programmi/Dev --name SATA
vaultsync roots add /mnt/games/Development --name NVMe
vaultsync roots list --json
vaultsync roots check
vaultsync projects discover --json
vaultsync projects discover --root-id "$ROOT_ID"
vaultsync projects discover --root /tmp/test-projects
vaultsync roots update "$ROOT_ID" --name Games --path /mnt/games/Development --order 0
vaultsync roots set-default "$ROOT_ID"
vaultsync roots disable "$ROOT_ID"
vaultsync roots enable "$ROOT_ID"
vaultsync roots remove "$ROOT_ID"
vaultsync list-projects --json
vaultsync projects relocate --project-id 12 --path /mnt/games/Development/Game
vaultsync projects relocate --project-id 12 --path /mnt/games/Development/Game --yes
```

Use IDs from the list commands. Order starts at zero. The first relocation command previews the change. The second applies it. A temporary `--root` leaves settings unchanged. Discovery returns available candidates and reports incomplete roots on stderr with exit code 2.

## Configuration and downgrade

An absent `ProjectRoots` uses the legacy `ProjectsRoot` or the platform default. An empty array disables discovery. `GetProjectRoots()` projects a configured legacy path into a stable entry without modifying the file. The first explicit edit writes the collection and preserves the existing configuration in `appsettings.before-project-roots.json` beside the settings file.

Use `AppConfigStore.UpdateProjectRootsAsync(roots, expectedRevision)` with the revision from the loaded configuration. Reload on conflict. Keep IDs unchanged when editing a location. Removing an entry leaves project records, files and backup history untouched.

Older versions may discard the collection and interpret an empty legacy path as the platform default. Before downgrading, close VaultSync, archive the current configuration securely, and restore the pre-edit copy as `appsettings.json`. This also restores unrelated settings from that point in time. Keep automatic jobs disabled until source paths are verified.

## Discovery limits

`ProjectDiscoveryService.ScanAsync` reports individual root failures. Four worker slots are shared across scans. The ten-second deadline includes queue time. A blocked native enumeration retains its slot until it returns. A timeout or partial scan cannot establish that files were removed.

A project registration records a local source fingerprint in the database. Directory IDs are observations of the filesystem. The project keeps its own SQLite ID and portable ExternalId. Linux also checks mount topology. An unexpected fingerprint blocks source operations until the original source returns or the user explicitly confirms a relocation. Device numbering and remote file IDs can change after reboot or reconnect. Older registrations without a stored fingerprint have limited evidence on first use.

Backup folders retain their slug and artifacts. A new `.vaultsync-owner` file records the portable project ID. Unmarked nonempty folders require matching local history before reuse. Preserve this file with the folder. If ownership is disputed, review the history or select a separate destination.

## Qualification

Track integration and release acceptance in [#939](https://github.com/ATAC-Helicopter/VaultSync/issues/939). The watcher checks periodically and catches up on rebind. Preflight and final checks cannot roll back changes made by an external mirror process during a disconnect. Linux registration refuses a second path when both observations identify the same backing directory through bind aliases. Existing registrations stay linked to their original source and history.

### Integrated Linux candidate, 18 December 2026

A private mount namespace tested the combined implementation with two real
bind mounts to one disposable source. Discovery returned one candidate. The
CLI refused a second registration through the alias and kept one project row.
Both folder and ZIP restore tests passed. Unmounting the registered path blocked
a snapshot and preserved history. Remounting restored source access and the
next snapshot matched the original digest. The standalone registration tests
also exercise the repository guard after a change in mount topology.

### Native storage evidence, 15 December 2026

[Hosted qualification run 49534263053](https://github.com/ATAC-Helicopter/VaultSync/actions/runs/49534263053) tested commit `69818e30fc34205331c49e94761f722cf18a7721`. Each runner passed both mounted-source recovery tests and 102 focused regression tests with zero skips.

| Runner | Fixture | Verified |
| --- | --- | --- |
| Windows | Temporary local SMB share over UNC and a local NTFS junction | Share removal and recreation, identity replacement, archive and folder recovery |
| Linux | Two live bind mounts on one backing directory | Alias discovery, unmount and remount, identity replacement, archive and folder recovery |
| macOS | Detachable APFS disk image and a directory symlink | Alias discovery, detach and reattach, identity replacement, archive and folder recovery |

The CLI recorded the SHA-256 digest `13d7a0b1cc2eab573772a5ceac70188da3e0cb8f4e2db4ab43ca1ba288c3b19f`. Both restores matched the fixture. The offline and replacement attempts left snapshot file history unchanged. Windows permits different local and SMB identifiers for the same folder.

The network fixture uses the Windows loopback server. Physical USB removal, a remote NAS outage during an active transfer and power loss were not exercised. For a hardware follow-up, use an explicitly designated disposable volume, a private config and database, and a separate temporary destination. Record the initial digest and project ID, eject between operations, check that no new recovery point or retention runs, reconnect, restore to a fresh folder and compare SHA-256. Keep unplanned disconnect fault injection confined to disposable lab equipment.
