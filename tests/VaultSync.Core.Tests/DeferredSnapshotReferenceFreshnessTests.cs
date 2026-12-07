using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Services;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class DeferredSnapshotReferenceFreshnessTests
{
    // Regress stale references in the fast snapshot path, separately from a post-copy edit.
    // The live source remains unchanged throughout the second backup.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task RepeatedBackupRefreshesChangedFileReference(
        bool archiveMode, bool preHashReference)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string backups = Directory.CreateDirectory(Path.Combine(root.Path, "backups")).FullName;
        string target = Directory.CreateDirectory(Path.Combine(root.Path, "restored")).FullName;
        string database = Path.Combine(root.Path, "qualification.db");
        const string name = "generation.bin";
        byte[] original = "generation-one"u8.ToArray();
        byte[] edited = "generation-two"u8.ToArray();
        string originalHash = Convert.ToHexString(SHA256.HashData(original));
        string editedHash = Convert.ToHexString(SHA256.HashData(edited));
        string sourceFile = Path.Combine(source, name);
        File.WriteAllBytes(sourceFile, original);
        DateTime firstWrite = DateTime.UtcNow.AddMinutes(-10);
        File.SetLastWriteTimeUtc(sourceFile, firstWrite);

        var repo = TestRepository.Create(database);
        int projectId = TestRepository.AddProject(repo, "Repeated reference qualification", source, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        var service = new BackupService(repo, configStore: new FixedConfigStore(database));
        var snapshots = new SnapshotService(repo, new HashService());
        BackupService.BackupRunResult first = await service.RunBackupAsync(
            project, backups, isAuto: false, useArchiveMode: archiveMode);
        Assert.True(first.BackupId > 0);
        Backup firstBackup = repo.GetBackupById(first.BackupId)!;
        await snapshots.HashMissingFilesAsync(project, firstBackup.SnapshotId);
        Assert.Equal(originalHash, Assert.Single(repo.GetFilesForSnapshot(firstBackup.SnapshotId)).HashSha256);

        File.WriteAllBytes(sourceFile, edited);
        File.SetLastWriteTimeUtc(sourceFile, firstWrite.AddMinutes(5));
        string[] currentSource = Observe(source);

        int? reference = preHashReference
            ? await snapshots.CreateSnapshotAsync(project, fullHash: false, hashNow: true)
            : null;
        BackupService.BackupRunResult second = await service.RunBackupAsync(
            project, backups, isAuto: false, useArchiveMode: archiveMode,
            fullSnapshotHash: false, reuseSnapshotId: reference);
        Assert.False(second.Cancelled);
        Assert.True(second.BackupId > 0);
        Backup secondBackup = repo.GetBackupById(second.BackupId)!;
        Assert.NotEqual(firstBackup.SnapshotId, secondBackup.SnapshotId);
        FileEntry secondEntry = Assert.Single(repo.GetFilesForSnapshot(secondBackup.SnapshotId));
        if (preHashReference)
            Assert.Equal(editedHash, secondEntry.HashSha256);
        else
            Assert.True(string.IsNullOrWhiteSpace(secondEntry.HashSha256));

        Assert.Equal(preHashReference ? 0 : 1,
            await snapshots.HashMissingFilesAsync(project, secondBackup.SnapshotId));
        Assert.Equal(editedHash, Assert.Single(repo.GetFilesForSnapshot(secondBackup.SnapshotId)).HashSha256);

        string stored = Path.IsPathFullyQualified(secondBackup.Path)
            ? secondBackup.Path : Path.Combine(backups, secondBackup.Path);
        string[] storedBefore = Observe(stored);
        await RestoreExecutionService.RestoreAsync(stored, target, null, [name], null, CancellationToken.None);
        Assert.Equal(edited, File.ReadAllBytes(Path.Combine(target, name)));

        // 1.8.x verifies an extracted directory against the latest snapshot.
        // For both storage modes, verify the independently restored bytes.
        Assert.Equal(secondBackup.SnapshotId, repo.GetLatestSnapshot(project.Id)!.Id);
        VerifyResult result = await new VerifyService(repo, new HashService())
            .VerifyAsync(project, target, percent: 100, full: true);
        Assert.Equal(1, result.Checked);
        Assert.Equal(1, result.Passed);
        Assert.Empty(result.Failures);
        Assert.Equal(currentSource, Observe(source));
        Assert.Equal(storedBefore, Observe(stored));
        Assert.Equal(originalHash, Assert.Single(repo.GetFilesForSnapshot(firstBackup.SnapshotId)).HashSha256);
    }

    [Theory]
    [InlineData("unchanged", false, true)]
    [InlineData("timestamp", false, false)]
    [InlineData("size", false, false)]
    [InlineData("unchanged", true, false)]
    public async Task DeferredSnapshotRetainsOnlyEligibleReferences(
        string scenario, bool fullHash, bool expectReuse)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string database = Path.Combine(root.Path, "qualification.db");
        string file = Path.Combine(source, "reference.bin");
        byte[] original = "original"u8.ToArray();
        File.WriteAllBytes(file, original);
        DateTime timestamp = DateTime.UtcNow.AddMinutes(-20);
        File.SetLastWriteTimeUtc(file, timestamp);
        DateTime recordedTimestamp = File.GetLastWriteTimeUtc(file);
        string expectedHash = Convert.ToHexString(SHA256.HashData(original));

        var repo = TestRepository.Create(database);
        int projectId = TestRepository.AddProject(repo, "Deferred eligibility", source, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        var service = new SnapshotService(repo, new HashService());
        int first = await service.CreateSnapshotAsync(project, fullHash: true, hashNow: true);
        Assert.Equal(expectedHash, Assert.Single(repo.GetFilesForSnapshot(first)).HashSha256);

        if (scenario == "timestamp")
        {
            File.WriteAllBytes(file, "modified"u8.ToArray());
            File.SetLastWriteTimeUtc(file, recordedTimestamp.AddMinutes(5));
        }
        else if (scenario == "size")
        {
            File.WriteAllBytes(file, "different-length"u8.ToArray());
            File.SetLastWriteTimeUtc(file, recordedTimestamp);
        }

        int second = await service.CreateSnapshotAsync(project, fullHash: fullHash, hashNow: false);
        FileEntry reference = Assert.Single(repo.GetFilesForSnapshot(second));
        if (expectReuse)
            Assert.Equal(expectedHash, reference.HashSha256);
        else
            Assert.True(string.IsNullOrWhiteSpace(reference.HashSha256));

        Assert.Equal(expectReuse ? 0 : 1, await service.HashMissingFilesAsync(project, second));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))),
            Assert.Single(repo.GetFilesForSnapshot(second)).HashSha256);
        Assert.Equal(expectedHash, Assert.Single(repo.GetFilesForSnapshot(first)).HashSha256);
    }

    private static string[] Observe(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/') + ":" +
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))))
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

    private sealed class FixedConfigStore(string database) : IAppConfigStore
    {
        private readonly AppConfig _config = new();
        public bool WasConfigMissingOnFirstLoad => false;
        public AppConfig GetSnapshot() => _config;
        public AppConfig Load() => _config;
        public void Save(AppConfig value) { }
        public Task SaveAsync(AppConfig value, CancellationToken ct = default) => Task.CompletedTask;
        public string GetDefaultDbPath() => database;
        public string ResolveDbPath(AppConfig value = null) => database;
    }
}
