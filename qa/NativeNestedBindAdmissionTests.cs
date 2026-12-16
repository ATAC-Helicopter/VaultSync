using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

// Qualification-only fixture: the hosted workflow creates and proves the
// real nested bind mount before this test executes. No silent platform skip.
public sealed class NativeNestedBindAdmissionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RealNestedBindRefusesBackupWithoutChangingCommittedHistory(bool existing, bool archive)
    {
        Assert.True(OperatingSystem.IsLinux());
        string source = Environment.GetEnvironmentVariable("VS_NATIVE_SOURCE")
            ?? throw new InvalidOperationException("Missing native source fixture");
        string alias = Environment.GetEnvironmentVariable("VS_NATIVE_ALIAS")
            ?? throw new InvalidOperationException("Missing native bind fixture");
        string witness = Path.Combine(source, "assets", "witness.txt");
        byte[] expected = File.ReadAllBytes(witness);
        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(alias, "witness.txt")));
        var identity = new FilesystemIdentityService();
        var nested = identity.Observe(Path.Combine(source, "assets"));
        Assert.NotNull(nested);
        Assert.Equal(nested, identity.Observe(alias));
        Assert.NotEqual(identity.Observe(source), identity.Observe(alias));

        using var scope = new TestAppConfigScope();
        using var temp = new TempDirectory();
        var repo = TestRepository.Create(Path.Combine(temp.Path, "history.db"));
        var project = repo.GetProjectById(TestRepository.AddProject(repo, "Native bind", source, "generic"))!;
        string safe = Directory.CreateDirectory(Path.Combine(temp.Path, "safe")).FullName;
        BackupSafetyService.EnsureSafeBackupRoot(source, safe);
        var backupService = new BackupService(repo);
        var committed = await backupService.RunBackupAsync(project, safe, isAuto: true, useArchiveMode: archive, writeMetadata: true);
        var oldBackup = Assert.Single(repo.GetBackupsForProject(project.Id));
        Assert.True(committed.BackupId > 0);
        Assert.Equal(committed.BackupId, oldBackup.Id);
        int[] oldSnapshots = repo.GetSnapshotsForProject(project.Id).Select(x => x.Id).Order().ToArray();
        Assert.NotEmpty(oldSnapshots);
        var oldFiles = Directory.GetFiles(safe, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).Select(p => (p, Hash: Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))))).ToArray();
        Assert.NotEmpty(oldFiles);

        string target = existing ? alias : Path.Combine(alias, "future");
        Assert.Equal(existing, Directory.Exists(target));
        foreach (string suffix in new[] { "", "/" })
        {
            var guard = Assert.Throws<InvalidOperationException>(() =>
                BackupSafetyService.EnsureSafeBackupRoot(source + suffix, target + suffix));
            Assert.Contains("overlap", guard.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Throws<InvalidOperationException>(() =>
                BackupSafetyService.EnsureSafeBackupRoot(target + suffix, source + suffix));
        }
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            backupService.RunBackupAsync(project, target, isAuto: true, useArchiveMode: archive,
                maxSnapshotsToKeep: 1, writeMetadata: true));
        Assert.Contains("overlap", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(oldBackup.Id, Assert.Single(repo.GetBackupsForProject(project.Id)).Id);
        Assert.Equal(oldSnapshots, repo.GetSnapshotsForProject(project.Id).Select(x => x.Id).Order().ToArray());
        Assert.Equal(oldFiles, Directory.GetFiles(safe, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).Select(p => (p, Hash: Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))))).ToArray());
        Assert.Equal(expected, File.ReadAllBytes(witness));
        Assert.Equal(new[] { "witness.txt" }, Directory.GetFileSystemEntries(alias).Select(Path.GetFileName).ToArray());
        Assert.False(Directory.Exists(Path.Combine(alias, "future")));
    }
}
