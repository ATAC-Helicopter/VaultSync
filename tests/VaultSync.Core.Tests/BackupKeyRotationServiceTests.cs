#nullable enable
using System;
using System.IO;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class BackupKeyRotationServiceTests
{
    [Theory]
    [InlineData(BackupProtectionFormat.VaultSync, BackupProtectionFormat.PortableZipAes)]
    [InlineData(BackupProtectionFormat.PortableZipAes, BackupProtectionFormat.VaultSync)]
    public void RotateEncryptedBackup_PreservesFormat_AndInvalidatesOldPassword(
        BackupProtectionFormat originalFormat, BackupProtectionFormat configuredFormat)
    {
        using var root = new TempDirectory();
        string backupFolder = BackupArchiveTestFactory.CreatePlainBackupFolder(root.Path);
        string original = BackupArchiveCryptoService.EncryptArchiveInPlace(backupFolder, "old-password",
            new BackupEncryptionConfig { Format = originalFormat }, compression: BackupArchiveCompression.None).EncryptedArchivePath;

        BackupKeyRotationService.RotationResult result = BackupKeyRotationService.RotateEncryptedBackup(
            backupFolder,
            oldPassword: "old-password",
            newPassword: "new-password",
            new BackupEncryptionConfig { Enabled = true, Format = configuredFormat });

        Assert.True(result.Success);
        Assert.True(result.TotalBytes > 0);
        Assert.Equal(original, BackupArchiveCryptoService.FindEncryptedArchive(backupFolder));
        if (originalFormat == BackupProtectionFormat.PortableZipAes)
            Assert.Equal(BackupArchiveCompression.None, BackupArchiveCryptoService.ReadArchiveCompression(backupFolder));

        string restoredWithNew = Path.Combine(backupFolder, "restored-new.zip");
        BackupArchiveCryptoService.DecryptArchiveToPlainZip(backupFolder, "new-password", restoredWithNew);
        Assert.True(File.Exists(restoredWithNew));

        string restoredWithOld = Path.Combine(backupFolder, "restored-old.zip");
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            BackupArchiveCryptoService.DecryptArchiveToPlainZip(backupFolder, "old-password", restoredWithOld));
        Assert.Equal(BackupArchiveCryptoService.InvalidPasswordOrCorruptedMessage, ex.Message);
    }

    [Fact]
    public void RotateEncryptedBackup_WithWrongOldPassword_LeavesOriginalArchiveIntact()
    {
        using var root = new TempDirectory();
        string backupFolder = BackupArchiveTestFactory.CreateEncryptedBackupFolder(
            root.Path,
            "old-password",
            "vaultsync key rotation test");
        string archivePath = Path.Combine(backupFolder, BackupArchiveCryptoService.EncryptedArchiveFileName);
        byte[] before = File.ReadAllBytes(archivePath);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            BackupKeyRotationService.RotateEncryptedBackup(
                backupFolder,
                oldPassword: "wrong-password",
                newPassword: "new-password",
                new BackupEncryptionConfig { Enabled = true }));
        Assert.Equal(BackupArchiveCryptoService.InvalidPasswordOrCorruptedMessage, ex.Message);

        byte[] after = File.ReadAllBytes(archivePath);
        Assert.Equal(before, after);

        string restoredWithOld = Path.Combine(backupFolder, "restored-old.zip");
        BackupArchiveCryptoService.DecryptArchiveToPlainZip(backupFolder, "old-password", restoredWithOld);
        Assert.True(File.Exists(restoredWithOld));
    }
}
