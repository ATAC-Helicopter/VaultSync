# VS-1909 · Offline APFS image lab

This experimental CLI path copies a stopped guest's standalone raw image to a
new, uncompressed, unencrypted file and restores it to another new file.
It accepts only 512-byte GPT with EFI then Apple APFS and an NXSB marker.
The marker identifies a candidate container. It cannot establish filesystem
health, volume roles, encryption status, seals, boot policy or bootability.
No attachment, physical restore, live capture, auxiliary VM state, Apple Silicon
multi-container layout or integration with the raw recovery worker is provided.
The release support matrix and #497 remain open for macOS.

## Focused disposable test on macOS or Linux

From the checkout with the pinned SDK, run

```sh
dotnet test tests/VaultSync.Core.Tests --filter FullyQualifiedName~ApfsOfflineCommandTests -m:1
```

The test calls the CLI entry point with synthetic GPT bytes in a temporary
directory. Running it on macOS exercises native file operations only.

## Native image check

Use a private, exclusively controlled local directory (mode 0700) with canonical
absolute paths and no symlink components. Use only disposable regular files.
Keep the guest stopped and its image detached throughout. Prevent concurrent
changes to files and directories. Allow space for two full copies. Use a trusted
independent record of the lowercase GPT disk GUID and whole-file SHA-256.
Never derive the restore pin from the potentially damaged capture.

Set WORK to the directory containing source.raw and DISK and SHA to those pins.
From the checkout run each command separately. After each dry run check the
entire JSON plan and set CAPTURE or RESTORE to its confirm value before proceeding.

```sh
dotnet run --project src/VaultSync.CLI -- apfs-offline capture "$WORK/source.raw" "$WORK/image.vsapfs" "$DISK" "$SHA" --dry-run
dotnet run --project src/VaultSync.CLI -- apfs-offline capture "$WORK/source.raw" "$WORK/image.vsapfs" "$DISK" "$SHA" --confirm "$CAPTURE"
dotnet run --project src/VaultSync.CLI -- apfs-offline restore "$WORK/image.vsapfs" "$WORK/restored.raw" "$DISK" "$SHA" --dry-run
dotnet run --project src/VaultSync.CLI -- apfs-offline restore "$WORK/image.vsapfs" "$WORK/restored.raw" "$DISK" "$SHA" --confirm "$RESTORE"
cmp "$WORK/source.raw" "$WORK/restored.raw"
```

Stop on any failure. Confirmation binds the reviewed plan and can be replayed
if the target is removed. It provides no authentication. Read-back hashes the
flushed staging file before publication. An interrupted process can leave a
private partial file. Preserve the original pins, commit, platform details,
plans and read-back results. Native filesystem validation and boot from an
isolated product-restored guest with the source absent still need separate evidence.
