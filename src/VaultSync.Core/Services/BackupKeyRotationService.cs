using System;
using System.IO;
using System.Threading;
using VaultSync.Core.Config;

namespace VaultSync.Core.Services;

public sealed class BackupKeyRotationService
{
    public sealed record RotationResult(
        bool Success,
        string CryptoDescriptorJson,
        long TotalBytes);

    public static RotationResult RotateEncryptedBackup(
        string backupFolder,
        string oldPassword,
        string newPassword,
        BackupEncryptionConfig targetConfig,
        CancellationToken ct = default)
    {
        ValidateRotationInputs(backupFolder, oldPassword, newPassword);

        string? sourceEncryptedPath = BackupArchiveCryptoService.FindEncryptedArchive(backupFolder);
        if (sourceEncryptedPath is null || !File.Exists(sourceEncryptedPath))
            throw new FileNotFoundException("Encrypted backup artifact not found.", sourceEncryptedPath);

        bool portableZip = Path.GetFileName(sourceEncryptedPath) == BackupArchiveCryptoService.PortableEncryptedArchiveFileName;
        var rotationConfig = new BackupEncryptionConfig
        {
            Format = portableZip ? BackupProtectionFormat.PortableZipAes : BackupProtectionFormat.VaultSync,
            Algorithm = targetConfig.Algorithm,
            KdfProfile = targetConfig.KdfProfile,
            KdfParamRef = targetConfig.KdfParamRef
        };

        string stagingRoot = Path.Combine(Path.GetTempPath(), $"vaultsync-rotate-{Guid.NewGuid():N}");
        string stagingBackupFolder = Path.Combine(stagingRoot, "backup");
        string rollbackSuffix = $".rotatebak-{Guid.NewGuid():N}";
        string rollbackEncryptedPath = sourceEncryptedPath + rollbackSuffix;
        string sourceMetadataPath = Path.Combine(backupFolder, BackupArchiveCryptoService.MetadataFileName);
        string rollbackMetadataPath = sourceMetadataPath + rollbackSuffix;
        bool movedEncryptedToRollback = false;
        bool movedMetadataToRollback = false;
        bool wroteNewEncrypted = false;
        bool wroteNewMetadata = false;

        try
        {
            PrivateDataPermissions.EnsureDirectory(stagingRoot);
            Directory.CreateDirectory(stagingBackupFolder);
            string stagingPlainArchive = Path.Combine(stagingBackupFolder, BackupArchiveCryptoService.PlainArchiveFileName);
            BackupArchiveCryptoService.DecryptArchiveToPlainZip(backupFolder, oldPassword, stagingPlainArchive, ct);

            BackupArchiveCryptoService.EncryptionResult encryptionResult = BackupArchiveCryptoService.EncryptArchiveInPlace(
                stagingBackupFolder,
                newPassword,
                rotationConfig,
                ct,
                portableZip ? BackupArchiveCryptoService.ReadArchiveCompression(backupFolder) : BackupArchiveCompression.Automatic);

            string stagedEncryptedPath = encryptionResult.EncryptedArchivePath;
            string stagedMetadataPath = Path.Combine(stagingBackupFolder, BackupArchiveCryptoService.MetadataFileName);
            if (!File.Exists(stagedEncryptedPath))
                throw new InvalidOperationException("Staging rotation output is missing encrypted archive.");

            // Swap atomically with rollback safety: original files are restored on any write failure.
            ct.ThrowIfCancellationRequested();
            File.Move(sourceEncryptedPath, rollbackEncryptedPath);
            movedEncryptedToRollback = true;
            if (File.Exists(sourceMetadataPath))
            {
                File.Move(sourceMetadataPath, rollbackMetadataPath);
                movedMetadataToRollback = true;
            }

            File.Move(stagedEncryptedPath, sourceEncryptedPath);
            wroteNewEncrypted = true;
            if (File.Exists(stagedMetadataPath))
            {
                File.Move(stagedMetadataPath, sourceMetadataPath);
                wroteNewMetadata = true;
            }

            TryDeleteFile(rollbackEncryptedPath);
            TryDeleteFile(rollbackMetadataPath);

            return new RotationResult(
                true,
                encryptionResult.Descriptor.ToMetadataJson(isEncrypted: true),
                encryptionResult.EncryptedBytes);
        }
        catch
        {
            // Atomic rollback: if we moved originals out, always restore them on any failure.
            RestoreRollbackFile(movedEncryptedToRollback, wroteNewEncrypted, rollbackEncryptedPath, sourceEncryptedPath);
            RestoreRollbackFile(movedMetadataToRollback, wroteNewMetadata, rollbackMetadataPath, sourceMetadataPath);
            throw;
        }
        finally
        {
            TryDeleteDirectory(stagingRoot);
        }
    }

    private static void ValidateRotationInputs(string backupFolder, string oldPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(backupFolder))
            throw new ArgumentException("Backup folder is required.", nameof(backupFolder));
        if (string.IsNullOrWhiteSpace(oldPassword))
            throw new ArgumentException("Old password is required.", nameof(oldPassword));
        if (string.IsNullOrWhiteSpace(newPassword))
            throw new ArgumentException("New password is required.", nameof(newPassword));
        if (!Directory.Exists(backupFolder))
            throw new DirectoryNotFoundException($"Backup folder '{backupFolder}' was not found.");
    }

    private static void RestoreRollbackFile(bool movedToRollback, bool wroteReplacement, string rollbackPath, string sourcePath)
    {
        if (!movedToRollback || !File.Exists(rollbackPath))
            return;

        if (wroteReplacement && File.Exists(sourcePath))
            TryDeleteFile(sourcePath);

        TryMoveForRollback(rollbackPath, sourcePath);
    }

    private static void TryMoveForRollback(string from, string to)
    {
        try
        {
            if (File.Exists(from))
                File.Move(from, to);
        }
        catch
        {
            // Best effort rollback.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best effort cleanup.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
