using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.Core.Repositories;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class BackupLifecycleFaultTests : IDisposable
{
    private readonly TempDirectory _tempDir = new();

    [Theory]
    [InlineData("scene.UNITY")]
    [InlineData("vehicle.Prefab")]
    [InlineData("vehicle.meta")]
    public async Task UnityArchivePolicy_ReducesTextSizeAndPreservesStandardZipReadback(string fileName)
    {
        string dbPath = Path.Combine(_tempDir.Path, "compression.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        byte[] text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 6000)
            .Select(i => $"--- !u!114 &{i}\nMonoBehaviour:\n  m_Name: Vehicle{i}\n  speed: {i % 200}\n")));
        byte[] binary = RandomNumberGenerator.GetBytes(8192);
        await File.WriteAllBytesAsync(Path.Combine(project.RootPath, fileName), text);
        await File.WriteAllBytesAsync(Path.Combine(project.RootPath, "binary.asset"), binary);
        await File.WriteAllBytesAsync(Path.Combine(project.RootPath, "image.png"), binary);
        string backupRoot = Path.Combine(_tempDir.Path, "compression-backups");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(repo, CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted: false), dbPath));

        string stagingRoot = Path.Combine(_tempDir.Path, ".vaultsync", "archive-staging");
        bool sawStagedArchive = false;
        var result = await service.RunBackupAsync(project, backupRoot, isAuto: false, useArchiveMode: true,
            progressCallback: (_, _, _) =>
            {
                if (Directory.Exists(stagingRoot))
                    sawStagedArchive |= Directory.EnumerateFiles(
                        stagingRoot, BackupArchiveCryptoService.PlainArchiveFileName, SearchOption.AllDirectories).Any();
            });
        Assert.True(sawStagedArchive);
        Assert.Empty(Directory.EnumerateFileSystemEntries(stagingRoot));
        Assert.False(result.Cancelled);
        Backup backup = repo.GetBackupById(result.BackupId)!;
        string folder = Path.Combine(backupRoot, backup.Path);
        Assert.True(File.Exists(Path.Combine(folder, ".vaultsync_complete")));
        using var archive = ZipFile.OpenRead(Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName));
        foreach (var (name, expected) in new[] { (fileName, text), ("binary.asset", binary), ("image.png", binary) })
        {
            var entry = archive.GetEntry(name)!;
            Assert.NotNull(entry);
            using var stream = entry.Open();
            using var decoded = new MemoryStream();
            await stream.CopyToAsync(decoded);
            Assert.Equal(expected, decoded.ToArray());
        }
        Assert.Equal(binary.Length, archive.GetEntry("image.png")!.CompressedLength);

        using var baselineBytes = new MemoryStream();
        using (var baseline = new ZipArchive(baselineBytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var stream = baseline.CreateEntry(fileName, CompressionLevel.Fastest).Open();
            stream.Write(text);
        }
        baselineBytes.Position = 0;
        using var baselineRead = new ZipArchive(baselineBytes, ZipArchiveMode.Read);
        Assert.True(archive.GetEntry(fileName)!.CompressedLength < baselineRead.GetEntry(fileName)!.CompressedLength);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompressionCancellation_PreservesPreviousBackupAndPublishesNoPartialState(bool encrypted)
    {
        string dbPath = Path.Combine(_tempDir.Path, "vaultsync.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted);
        string backupRoot = Path.Combine(_tempDir.Path, "backups");
        Directory.CreateDirectory(backupRoot);

        AppConfig config = CreateConfig(encrypted);
        var service = new BackupService(
            repo,
            CreateSecretService(),
            new FixedConfigStore(config, dbPath));

        BackupService.BackupRunResult baseline = await service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            useArchiveMode: true,
            enableCheckpointedRetry: true);

        Backup knownGood = repo.GetBackupById(baseline.BackupId)!;
        string knownGoodFolder = Path.Combine(backupRoot, knownGood.Path);
        string artifactName = encrypted
            ? BackupArchiveCryptoService.EncryptedArchiveFileName
            : BackupArchiveCryptoService.PlainArchiveFileName;
        string knownGoodArtifact = Path.Combine(knownGoodFolder, artifactName);
        byte[] knownGoodHash = SHA256.HashData(await File.ReadAllBytesAsync(knownGoodArtifact));

        // Force a fresh archive with enough data to guarantee a compression callback.
        byte[] changedPayload = Enumerable.Range(0, 2 * 1024 * 1024)
            .Select(index => (byte)(index % 251))
            .ToArray();
        await File.WriteAllBytesAsync(Path.Combine(project.RootPath, "changed.bin"), changedPayload);

        bool cancelledDuringCompression = false;
        BackupService.BackupRunResult interrupted = await service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            progressCallback: (_, _, status) =>
            {
                if (cancelledDuringCompression || !status.Contains("Compressing", StringComparison.Ordinal))
                    return;

                cancelledDuringCompression = true;
                service.CancelBackup(project.Id);
            },
            useArchiveMode: true,
            enableCheckpointedRetry: true);

        Assert.True(cancelledDuringCompression);
        Assert.True(interrupted.Cancelled);
        Assert.Equal(0, interrupted.BackupId);

        Backup[] indexedBackups = repo.GetBackupsForProject(project.Id).ToArray();
        Backup remaining = Assert.Single(indexedBackups);
        Assert.Equal(knownGood.Id, remaining.Id);
        Assert.True(File.Exists(Path.Combine(knownGoodFolder, ".vaultsync_complete")));
        Assert.Equal(knownGoodHash, SHA256.HashData(await File.ReadAllBytesAsync(knownGoodArtifact)));

        string projectBackupRoot = Path.GetDirectoryName(knownGoodFolder)!;
        string remainingFolder = Assert.Single(Directory.GetDirectories(projectBackupRoot));
        Assert.Equal(
            Path.GetFullPath(knownGoodFolder),
            Path.GetFullPath(remainingFolder));
        Assert.Empty(Directory.EnumerateFiles(projectBackupRoot, ".vaultsync_inprogress", SearchOption.AllDirectories));
        Assert.Empty(Directory.EnumerateFiles(projectBackupRoot, ".vaultsync_resume.json", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task DestinationRemovedDuringSnapshot_IsNotRecreatedForBackup()
    {
        string dbPath = Path.Combine(_tempDir.Path, "vaultsync.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        string backupRoot = Path.Combine(_tempDir.Path, "backups");
        string detachedRoot = Path.Combine(_tempDir.Path, "detached");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(repo, CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted: false), dbPath));
        int preparations = 0;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunBackupAsync(
            project, backupRoot, isAuto: false, useArchiveMode: true,
            progressCallback: (_, status, _) =>
            {
                if (status == "Preparing backup..." && ++preparations == 2)
                    Directory.Move(backupRoot, detachedRoot);
            }));

        Assert.Contains("does not exist or is not accessible", error.Message);
        Assert.False(Directory.Exists(backupRoot));
        string projectDestination = Path.Combine(detachedRoot, BackupService.GetProjectBackupFolderName(project.Name));
        string marker = Path.Combine(projectDestination, ".vaultsync-owner");
        Assert.Equal(marker, Assert.Single(Directory.EnumerateFileSystemEntries(projectDestination)));
        Assert.Equal(repo.GetProjectById(project.Id)!.ExternalId, File.ReadAllText(marker));
        Assert.Empty(repo.GetBackupsForProject(project.Id));
        Assert.Empty(repo.GetSnapshotsForProject(project.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceFileLossDuringCompression_FailsWithoutPublishingIncompleteBackup(bool encrypted)
    {
        string dbPath = Path.Combine(_tempDir.Path, "source-loss.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted);
        string secondSource = Path.Combine(project.RootPath, "second.bin");
        await File.WriteAllBytesAsync(
            secondSource,
            Enumerable.Range(0, 1024 * 1024).Select(index => (byte)(index % 251)).ToArray());
        string backupRoot = Path.Combine(_tempDir.Path, "source-loss-backups");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(
            repo,
            CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted), dbPath));

        bool faultInjected = false;
        IOException error = await Assert.ThrowsAsync<IOException>(() => service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            progressCallback: (_, currentFile, _) =>
            {
                if (faultInjected ||
                    !string.Equals(currentFile, "Preparing archive backup...", StringComparison.Ordinal))
                {
                    return;
                }

                File.Delete(secondSource);
                faultInjected = true;
            },
            useArchiveMode: true,
            enableCheckpointedRetry: true));

        Assert.True(faultInjected);
        Assert.Empty(repo.GetSnapshotsForProject(project.Id));
        Assert.Contains("could not read required source file", error.Message, StringComparison.Ordinal);
        Assert.Empty(repo.GetBackupsForProject(project.Id));

        string projectBackupRoot = Path.Combine(
            backupRoot,
            BackupService.GetProjectBackupFolderName(project.Name));
        Assert.True(Directory.Exists(projectBackupRoot));
        Assert.Empty(Directory.GetDirectories(projectBackupRoot));
        Assert.Empty(Directory.EnumerateFiles(projectBackupRoot, ".vaultsync_inprogress", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task CancellationFromFinalProgress_DoesNotDeleteCommittedBackup()
    {
        string dbPath = Path.Combine(_tempDir.Path, "final-progress.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        string backupRoot = Path.Combine(_tempDir.Path, "final-progress-backups");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(
            repo,
            CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted: false), dbPath));

        bool cancellationRequested = false;
        BackupService.BackupRunResult result = await service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            progressCallback: (percent, _, status) =>
            {
                if (cancellationRequested || percent < 100 || !status.StartsWith("Backup completed", StringComparison.Ordinal))
                    return;

                cancellationRequested = true;
                service.CancelBackup(project.Id);
            },
            useArchiveMode: true);

        Assert.True(cancellationRequested);
        Assert.False(result.Cancelled);
        Backup backup = Assert.IsType<Backup>(repo.GetBackupById(result.BackupId));
        string backupFolder = Path.Combine(backupRoot, backup.Path);
        Assert.True(Directory.Exists(backupFolder));
        Assert.True(File.Exists(Path.Combine(backupFolder, ".vaultsync_complete")));
        Assert.False(File.Exists(Path.Combine(backupFolder, ".vaultsync_inprogress")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadCancellation_PreservesPreviousBackupAndPublishesNoPartialState(bool encrypted)
    {
        string dbPath = Path.Combine(_tempDir.Path, $"upload-cancellation-{encrypted}.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted);
        string backupRoot = Path.Combine(_tempDir.Path, $"upload-cancellation-backups-{encrypted}");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(
            repo,
            CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted), dbPath));

        BackupService.BackupRunResult baseline = await service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            useArchiveMode: true);
        Backup knownGood = Assert.IsType<Backup>(repo.GetBackupById(baseline.BackupId));
        string knownGoodFolder = Path.Combine(backupRoot, knownGood.Path);

        await File.WriteAllBytesAsync(
            Path.Combine(project.RootPath, "changed-upload.bin"),
            RandomNumberGenerator.GetBytes(4 * 1024 * 1024));
        bool cancelledDuringUpload = false;
        BackupService.BackupRunResult interrupted = await service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            progressCallback: (_, _, status) =>
            {
                if (cancelledDuringUpload || !status.Contains("Uploading archive", StringComparison.Ordinal))
                    return;

                cancelledDuringUpload = true;
                service.CancelBackup(project.Id);
            },
            useArchiveMode: true,
            archiveUploadBufferBytes: 256 * 1024,
            preferParallelArchiveUpload: true,
            enableCheckpointedRetry: true);

        Assert.True(cancelledDuringUpload);
        Assert.True(interrupted.Cancelled);
        Assert.Equal(0, interrupted.BackupId);
        Backup remaining = Assert.Single(repo.GetBackupsForProject(project.Id));
        Assert.Equal(knownGood.Id, remaining.Id);
        Assert.True(File.Exists(Path.Combine(knownGoodFolder, ".vaultsync_complete")));
        Assert.Equal(
            Path.GetFullPath(knownGoodFolder),
            Path.GetFullPath(Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(knownGoodFolder)!))));
    }

    [Fact]
    public async Task DestinationArchiveLossDuringUpload_DoesNotPublishBackupMetadata()
    {
        string dbPath = Path.Combine(_tempDir.Path, "destination-loss.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        await File.WriteAllBytesAsync(
            Path.Combine(project.RootPath, "destination-loss.bin"),
            RandomNumberGenerator.GetBytes(4 * 1024 * 1024));
        string backupRoot = Path.Combine(_tempDir.Path, "destination-loss-backups");
        Directory.CreateDirectory(backupRoot);
        var service = new BackupService(
            repo,
            CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted: false), dbPath));

        bool destinationRemoved = false;
        await Assert.ThrowsAnyAsync<IOException>(() => service.RunBackupAsync(
            project,
            backupRoot,
            isAuto: false,
            progressCallback: (percent, _, status) =>
            {
                if (destinationRemoved || percent < 100 || !status.Contains("Uploading archive", StringComparison.Ordinal))
                    return;

                destinationRemoved = true;
                string projectBackupRoot = Path.Combine(
                    backupRoot,
                    BackupService.GetProjectBackupFolderName(project.Name));
                string activeFolder = Assert.Single(Directory.GetDirectories(projectBackupRoot));
                File.Delete(Path.Combine(activeFolder, BackupArchiveCryptoService.PlainArchiveFileName));
            },
            useArchiveMode: true,
            archiveUploadBufferBytes: 256 * 1024,
            preferParallelArchiveUpload: false,
            enableCheckpointedRetry: false));

        Assert.True(destinationRemoved);
        Assert.Empty(repo.GetBackupsForProject(project.Id));
        string projectFolder = Path.Combine(backupRoot, BackupService.GetProjectBackupFolderName(project.Name));
        Assert.Empty(Directory.GetDirectories(projectFolder));
    }

    [Fact]
    public async Task HashCancellation_PreservesPreviousSnapshotAndPublishesNoPartialSnapshot()
    {
        string dbPath = Path.Combine(_tempDir.Path, "hash-cancellation.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        var baselineService = new SnapshotService(repo, new HashService());
        string scanCachePath = GetScanCachePath(project);

        try
        {
            int baselineId = await baselineService.CreateSnapshotAsync(project, fullHash: true);
            FileEntry[] baselineFiles = [.. repo.GetFilesForSnapshot(baselineId)];
            byte[] baselineCache = await File.ReadAllBytesAsync(scanCachePath);

            await File.WriteAllTextAsync(
                Path.Combine(project.RootPath, "pending.txt"),
                "must not enter a cancelled snapshot",
                Encoding.UTF8);
            var blockingHash = new BlockingHashService();
            var service = new SnapshotService(repo, blockingHash);
            using var cancellation = new CancellationTokenSource();

            Task<int> createTask = service.CreateSnapshotAsync(
                project,
                fullHash: true,
                maxSnapshotsToKeep: null,
                ct: cancellation.Token);
            await blockingHash.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => createTask);
            Snapshot remaining = Assert.Single(repo.GetSnapshotsForProject(project.Name));
            Assert.Equal(baselineId, remaining.Id);
            Assert.Equal(baselineFiles, repo.GetFilesForSnapshot(baselineId));
            Assert.Equal(baselineCache, await File.ReadAllBytesAsync(scanCachePath));
        }
        finally
        {
            File.Delete(scanCachePath);
        }
    }

    [Fact]
    public async Task DeferredHashCancellation_PublishesNoPartialHashes()
    {
        string dbPath = Path.Combine(_tempDir.Path, "deferred-hash-cancellation.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        var baselineService = new SnapshotService(repo, new HashService());
        string scanCachePath = GetScanCachePath(project);

        try
        {
            int snapshotId = await baselineService.CreateSnapshotAsync(
                project,
                fullHash: true,
                hashNow: false,
                maxSnapshotsToKeep: null,
                ct: CancellationToken.None);
            Assert.All(repo.GetFilesForSnapshot(snapshotId), file => Assert.Empty(file.HashSha256));

            var blockingHash = new BlockingHashService();
            var service = new SnapshotService(repo, blockingHash);
            using var cancellation = new CancellationTokenSource();
            Task<int> hashTask = service.HashMissingFilesAsync(project, snapshotId, cancellation.Token);
            await blockingHash.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hashTask);
            Assert.All(repo.GetFilesForSnapshot(snapshotId), file => Assert.Empty(file.HashSha256));
        }
        finally
        {
            File.Delete(scanCachePath);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ParallelArchiveIoFailure_FallsBackAndOnlyPublishesVerifiedBytes(bool recoverable)
    {
        string dbPath = Path.Combine(_tempDir.Path, "parallel-archive.db");
        SqliteRepository repo = TestRepository.Create(dbPath);
        Project project = CreateProject(repo, encrypted: false);
        byte[] source = RandomNumberGenerator.GetBytes(3 * 1024 * 1024);
        await File.WriteAllBytesAsync(Path.Combine(project.RootPath, "parallel.png"), source);
        string backupRoot = Directory.CreateDirectory(Path.Combine(_tempDir.Path, "backups")).FullName;
        var service = new BackupService(repo, CreateSecretService(),
            new FixedConfigStore(CreateConfig(encrypted: false), dbPath));
        int uploadCallbacks = 0;

        Task<BackupService.BackupRunResult> RunBackup() => service.RunBackupAsync(
            project, backupRoot, isAuto: false, useArchiveMode: true,
            archiveUploadBufferBytes: 256 * 1024, preferParallelArchiveUpload: true,
            progressCallback: (_, _, status) =>
            {
                if (!status.Contains("Uploading archive", StringComparison.Ordinal))
                    return;

                if (status.EndsWith("Finalizing", StringComparison.Ordinal) &&
                    Interlocked.CompareExchange(ref uploadCallbacks, 1, 0) == 0)
                {
                    // Simulate a partially corrupted transfer even though the archive was preallocated.
                    string partial = Assert.Single(Directory.EnumerateFiles(
                        backupRoot, BackupArchiveCryptoService.PlainArchiveFileName, SearchOption.AllDirectories));
                    using var stream = new FileStream(partial, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
                    stream.WriteByte(0);
                    throw new IOException("Injected archive upload I/O failure.");
                }

                if (Volatile.Read(ref uploadCallbacks) != 0)
                {
                    Interlocked.Increment(ref uploadCallbacks);
                    if (!recoverable)
                        throw new IOException("Injected persistent archive upload I/O failure.");
                }
            });

        if (!recoverable)
        {
            await Assert.ThrowsAsync<IOException>(RunBackup);
            Assert.Empty(repo.GetBackupsForProject(project.Id));
            Assert.Empty(Directory.EnumerateFiles(backupRoot, ".vaultsync_complete", SearchOption.AllDirectories));
            Assert.True(uploadCallbacks >= 2);
            return;
        }

        BackupService.BackupRunResult result = await RunBackup();
        Assert.True(uploadCallbacks >= 2);
        Assert.False(result.Cancelled);
        Backup backup = Assert.Single(repo.GetBackupsForProject(project.Id));
        string folder = Path.Combine(backupRoot, backup.Path);
        Assert.True(File.Exists(Path.Combine(folder, ".vaultsync_complete")));
        using var archive = ZipFile.OpenRead(Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName));
        using var stream = archive.GetEntry("parallel.png")!.Open();
        Assert.Equal(SHA256.HashData(source), await SHA256.HashDataAsync(stream));
    }

    private Project CreateProject(SqliteRepository repo, bool encrypted)
    {
        string sourceRoot = Path.Combine(_tempDir.Path, "source");
        Directory.CreateDirectory(sourceRoot);
        File.WriteAllText(Path.Combine(sourceRoot, "baseline.txt"), "known-good", Encoding.UTF8);

        int projectId = TestRepository.AddProject(repo, "Lifecycle", sourceRoot, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        return encrypted
            ? project with
            {
                EncryptionPolicy = ProjectEncryptionPolicy.Encrypted,
                EncryptionKeyRef = "project-key-ref"
            }
            : project;
    }

    private static AppConfig CreateConfig(bool encrypted)
    {
        var config = new AppConfig();
        config.Backups.Encryption.Enabled = encrypted;
        config.Backups.Encryption.KeyRef = encrypted ? "global-key-ref" : string.Empty;
        return config;
    }

    private static BackupEncryptionSecretService CreateSecretService()
        => new(
            (existing, _) => existing ?? "generated-key-ref",
            (keyRef, _, _, _) => keyRef == "project-key-ref" ? "test-password" : null,
            (_, _, _, _) => { },
            (_, _) => { });

    private static string GetScanCachePath(Project project) =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "VaultSync",
            "cache",
            "scan",
            $"{project.Id}.json");

    public void Dispose()
    {
        _tempDir.Dispose();
    }

    private sealed class FixedConfigStore(AppConfig config, string dbPath) : IAppConfigStore
    {
        public bool WasConfigMissingOnFirstLoad => false;
        public AppConfig GetSnapshot() => config;
        public AppConfig Load() => config;
        public void Save(AppConfig value) { }
        public Task SaveAsync(AppConfig value, CancellationToken ct = default) => Task.CompletedTask;
        public string GetDefaultDbPath() => dbPath;
        public string ResolveDbPath(AppConfig value = null) => dbPath;
    }

    private sealed class BlockingHashService : HashService
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task<string> Sha256Async(
            string file,
            CancellationToken ct = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return string.Empty;
        }
    }
}
