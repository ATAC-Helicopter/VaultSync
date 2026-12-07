using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class BackupOverlapBoundaryQualificationTests
{
    [Theory]
    [InlineData("nested", false, false)]
    [InlineData("nested", false, true)]
    [InlineData("nested", true, false)]
    [InlineData("nested", true, true)]
    [InlineData("inverse", false, false)]
    [InlineData("inverse", false, true)]
    [InlineData("inverse", true, false)]
    [InlineData("inverse", true, true)]
    [InlineData("same", false, false)]
    [InlineData("same", false, true)]
    [InlineData("same", true, false)]
    [InlineData("same", true, true)]
    public async Task UnsafeTopologyRejectedBeforeBackupArtifacts(string topology, bool archive, bool automatic)
    {
        using var fixture = new TempDirectory();
        string root = Path.Combine(fixture.Path, "fixture");
        string source = topology == "inverse" ? Path.Combine(root, "source") : root;
        string destination = topology == "nested" ? Path.Combine(source, "custom-output") : root;
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(source, "important.txt"), "source sentinel");
        string[] before = Manifest(root);
        string database = Path.Combine(fixture.Path, "test.db");
        var repo = TestRepository.Create(database);
        int id = TestRepository.AddProject(repo, "Overlap guard qualification", source, preset: string.Empty);
        var project = repo.GetProjectById(id)!;
        var service = new BackupService(repo, configStore: new FixedConfigStore(database));

        var preflight = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.PreflightBackupAsync(project, destination, useArchiveMode: archive));
        Assert.Contains("Unsafe backup destination", preflight.Message, StringComparison.Ordinal);
        var run = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunBackupAsync(project, destination, isAuto: automatic, useArchiveMode: archive));
        Assert.Contains("Unsafe backup destination", run.Message, StringComparison.Ordinal);
        Assert.Equal(before, Manifest(root));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PreferredFinalRootCannotBypassTopologyGuard(bool archive, bool automatic)
    {
        using var fixture = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(fixture.Path, "source")).FullName;
        string staging = Directory.CreateDirectory(Path.Combine(fixture.Path, "staging")).FullName;
        string final = Directory.CreateDirectory(Path.Combine(source, "custom-output")).FullName;
        File.WriteAllText(Path.Combine(source, "important.txt"), "source sentinel");
        string[] before = Manifest(source);
        string database = Path.Combine(fixture.Path, "test.db");
        var repo = TestRepository.Create(database);
        int id = TestRepository.AddProject(repo, "Final guard qualification", source, preset: string.Empty);
        var service = new BackupService(repo, configStore: new FixedConfigStore(database));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RunBackupAsync(repo.GetProjectById(id)!, staging, isAuto: automatic,
                useArchiveMode: archive, preferredFinalBackupRoot: final));
        Assert.Contains("Unsafe backup destination", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(staging));
        Assert.Equal(before, Manifest(source));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GenuineSiblingDestinationRemainsAccepted(bool archive)
    {
        using var fixture = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(fixture.Path, "source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(fixture.Path, "source-output")).FullName;
        File.WriteAllText(Path.Combine(source, "important.txt"), "source sentinel");
        string[] before = Manifest(source);
        string database = Path.Combine(fixture.Path, "test.db");
        var repo = TestRepository.Create(database);
        int id = TestRepository.AddProject(repo, "Sibling guard control", source, preset: string.Empty);
        var service = new BackupService(repo, configStore: new FixedConfigStore(database));
        var project = repo.GetProjectById(id)!;
        await service.PreflightBackupAsync(project, destination, useArchiveMode: archive);
        Assert.Empty(Directory.EnumerateFileSystemEntries(destination));
        for (int generation = 0; generation < 3; generation++)
        {
            var run = await service.RunBackupAsync(project, destination, isAuto: false, useArchiveMode: archive);
            Assert.False(run.Cancelled);
            Assert.True(run.BackupId > 0);
            var backup = repo.GetBackupById(run.BackupId)!;
            string stored = Path.IsPathFullyQualified(backup.Path) ? backup.Path : Path.Combine(destination, backup.Path);
            string restored = Directory.CreateDirectory(Path.Combine(fixture.Path, $"restore-{generation}")).FullName;
            await VaultSync.UI.Services.RestoreExecutionService.RestoreAsync(stored, restored, null,
                ["important.txt"], null, CancellationToken.None);
            Assert.Equal("source sentinel", File.ReadAllText(Path.Combine(restored, "important.txt")));
            Assert.Equal(before, Manifest(source));
            Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId));
            if (archive)
            {
                using var zip = System.IO.Compression.ZipFile.OpenRead(
                    Path.Combine(stored, BackupArchiveCryptoService.PlainArchiveFileName));
                Assert.Equal("important.txt", Assert.Single(zip.Entries).FullName);
            }
        }
    }

    private static string[] Manifest(string root) => Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(root, path) + ":" + (Directory.Exists(path) ? "dir" :
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))))
        .OrderBy(x => x, StringComparer.Ordinal).ToArray();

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
