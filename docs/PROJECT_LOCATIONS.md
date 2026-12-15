# Project locations — development preview

The Core API supports read-only scans of multiple project locations. Existing project actions still use only the enabled default location. Do not enable multi-location registration or unattended relocation until project identity, storage ownership and source mount validation are enforced across all write paths.

## Configuration and downgrade

An absent `ProjectRoots` uses the legacy `ProjectsRoot` or the platform default. An empty array disables discovery. `GetProjectRoots()` projects a configured legacy path into a stable entry without modifying the file. The first explicit edit writes the collection and preserves the existing configuration in `appsettings.before-project-roots.json` beside the settings file.

Use `AppConfigStore.UpdateProjectRootsAsync(roots, expectedRevision)` with the revision from the loaded configuration. Reload on conflict. Keep IDs unchanged when editing a location. Removing an entry leaves project records, files and backup history untouched.

Older versions may discard the collection and interpret an empty legacy path as the platform default. Before downgrading, close VaultSync, archive the current configuration securely, and restore the pre-edit copy as `appsettings.json`. This also restores unrelated settings from that point in time. Keep automatic jobs disabled until source paths are verified.

## Discovery limits

`ProjectDiscoveryService.ScanAsync` reports individual root failures. Four worker slots are shared across scans. The ten-second deadline includes queue time. A blocked native enumeration retains its slot until it returns. A timeout or partial scan cannot establish that files were removed.

Directory identities are observations for alias detection within a scan. If identity is unavailable, distinct paths remain separate. The backup overlap check supplements path and link checks with physical ancestor comparisons. It cannot prove mount continuity, detect every nested bind mount, or validate remote file IDs. Platform-specific integration and recovery qualification remain open.
