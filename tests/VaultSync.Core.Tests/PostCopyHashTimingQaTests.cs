using System;
using System.IO;
using System.IO.Compression;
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

public sealed class PostCopyHashTimingQaTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DeferredHashMustNotReplaceStoredGenerationWithLaterLiveBytes(bool archiveMode, bool preserveTimestamp)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path,"source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path,"destination")).FullName;
        string restored = Directory.CreateDirectory(Path.Combine(root.Path,"restored")).FullName;
        string database = Path.Combine(root.Path,"qa.db");
        string name = "generation.bin";
        string sourceFile = Path.Combine(source,name);
        byte[] original = "generation-one"u8.ToArray();
        byte[] edited = "generation-two"u8.ToArray();
        string originalHash = Convert.ToHexString(SHA256.HashData(original));
        string editedHash = Convert.ToHexString(SHA256.HashData(edited));
        File.WriteAllBytes(sourceFile,original);
        File.SetLastWriteTimeUtc(sourceFile,DateTime.UtcNow.AddMinutes(-10));
        DateTime originalTimestamp = File.GetLastWriteTimeUtc(sourceFile);
        var repo = TestRepository.Create(database);
        int id = TestRepository.AddProject(repo,"Post-copy timing QA",source,preset:string.Empty);
        Project project = repo.GetProjectById(id)!;
        var service = new BackupService(repo,configStore:new FixedConfigStore(database));
        var result = await service.RunBackupAsync(project,destination,isAuto:false,useArchiveMode:archiveMode,fullSnapshotHash:false);
        Assert.False(result.Cancelled);
        Assert.True(result.BackupId>0);
        Backup backup = repo.GetBackupById(result.BackupId)!;
        Assert.Equal(originalHash, Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId)).HashSha256);
        File.WriteAllBytes(sourceFile,edited);
        File.SetLastWriteTimeUtc(sourceFile,preserveTimestamp ? originalTimestamp : DateTime.UtcNow.AddMinutes(-2));
        string folder = Path.IsPathFullyQualified(backup.Path) ? backup.Path : Path.Combine(destination,backup.Path);
        await RestoreExecutionService.RestoreAsync(folder,restored,null,[name],null,CancellationToken.None);
        Assert.Equal(original,File.ReadAllBytes(Path.Combine(restored,name)));
        var snapshotService = new SnapshotService(repo,new HashService());
        Assert.Equal(0, await snapshotService.HashMissingFilesAsync(project,backup.SnapshotId));
        var entry = Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId));
        var verification = Assert.IsType<VerifyResult>(await new VerifyService(repo,new HashService()).VerifyStoredBackupAsync(backup,destination));
        Assert.Equal(edited,File.ReadAllBytes(sourceFile));
        Console.WriteLine($"archive={archiveMode}; expected stored={originalHash}; live={editedHash}; recorded={entry.HashSha256}; passed={verification.Passed}; failures={verification.Failures.Count}");
        Assert.Equal(originalHash,entry.HashSha256);
        Assert.Equal(1,verification.Passed);
        Assert.Empty(verification.Failures);

        // The independent expected reference must not be regenerated from
        // damaged stored bytes or the changed live source.
        if (archiveMode)
        {
            using var zip = ZipFile.Open(Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName), ZipArchiveMode.Update);
            zip.GetEntry(name)!.Delete();
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(edited);
        }
        else
        {
            File.WriteAllBytes(Path.Combine(folder,name),edited);
        }
        var damaged = Assert.IsType<VerifyResult>(await new VerifyService(repo,new HashService()).VerifyStoredBackupAsync(backup,destination));
        Assert.Equal(0,damaged.Passed);
        Assert.Equal("hash-mismatch",Assert.Single(damaged.Failures).Reason);
        Assert.Equal(originalHash,Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId)).HashSha256);
    }

    [Fact]
    public async Task LegacyCommittedMissingHashRemainsUnverifiable()
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path,"source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path,"destination")).FullName;
        string folder = Directory.CreateDirectory(Path.Combine(destination,"backup")).FullName;
        string file = Path.Combine(source,"generation.bin");
        File.WriteAllBytes(file,"original"u8.ToArray());
        File.WriteAllBytes(Path.Combine(folder,"generation.bin"),"original"u8.ToArray());
        var repo = TestRepository.Create(Path.Combine(root.Path,"qa.db"));
        int id = TestRepository.AddProject(repo,"Legacy QA",source,preset:string.Empty);
        Project project = repo.GetProjectById(id)!;
        var service = new SnapshotService(repo,new HashService());
        int snapshot = await service.CreateSnapshotAsync(project,fullHash:true,hashNow:false);
        int backupId = repo.CreateBackup(id,snapshot,"manual",8,"backup",destination,"QA");
        Backup backup = repo.GetBackupById(backupId)!;
        Assert.Equal(0,await service.HashMissingFilesAsync(project,snapshot));
        Assert.True(string.IsNullOrWhiteSpace(Assert.Single(repo.GetFilesForSnapshot(snapshot)).HashSha256));
        var result = Assert.IsType<VerifyResult>(await new VerifyService(repo,new HashService()).VerifyStoredBackupAsync(backup,destination));
        Assert.Equal(0,result.Passed);
        Assert.Single(result.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedSnapshotCannotBeRebasedAfterFirstDestination(bool archiveMode)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path,"source")).FullName;
        string firstDestination = Directory.CreateDirectory(Path.Combine(root.Path,"first")).FullName;
        string secondDestination = Directory.CreateDirectory(Path.Combine(root.Path,"second")).FullName;
        string database = Path.Combine(root.Path,"qa.db");
        string file = Path.Combine(source,"generation.bin");
        File.WriteAllBytes(file,"generation-one"u8.ToArray());
        string expected = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        var repo = TestRepository.Create(database);
        int id = TestRepository.AddProject(repo,"Shared reference QA",source,preset:string.Empty);
        Project project = repo.GetProjectById(id)!;
        var service = new BackupService(repo,configStore:new FixedConfigStore(database));
        var first = await service.RunBackupAsync(project,firstDestination,isAuto:false,useArchiveMode:archiveMode,fullSnapshotHash:false);
        Assert.True(first.BackupId>0);
        Backup firstBackup = repo.GetBackupById(first.BackupId)!;
        File.WriteAllBytes(file,"generation-two"u8.ToArray());
        File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddMinutes(2));
        var second = await service.RunBackupAsync(project,secondDestination,isAuto:false,useArchiveMode:archiveMode,fullSnapshotHash:false,reuseSnapshotId:firstBackup.SnapshotId);
        Assert.True(second.BackupId>0);
        Backup secondBackup = repo.GetBackupById(second.BackupId)!;
        Assert.Equal(firstBackup.SnapshotId,secondBackup.SnapshotId);
        Assert.Equal(expected,Assert.Single(repo.GetFilesForSnapshot(firstBackup.SnapshotId)).HashSha256);
        var verifier = new VerifyService(repo,new HashService());
        Assert.Equal(1,Assert.IsType<VerifyResult>(await verifier.VerifyStoredBackupAsync(firstBackup,firstDestination)).Passed);
        Assert.Equal(0,Assert.IsType<VerifyResult>(await verifier.VerifyStoredBackupAsync(secondBackup,secondDestination)).Passed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangeBetweenReferenceAndCopyDoesNotRebaseExpectedHash(bool archiveMode)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path, "destination")).FullName;
        string database = Path.Combine(root.Path, "qa.db");
        string file = Path.Combine(source, "generation.bin");
        byte[] original = "generation-one"u8.ToArray();
        byte[] changed = "generation-two"u8.ToArray();
        File.WriteAllBytes(file, original);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(-10));
        DateTime timestamp = File.GetLastWriteTimeUtc(file);
        var repo = TestRepository.Create(database);
        int projectId = TestRepository.AddProject(repo, "Copy boundary QA", source, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        var service = new BackupService(repo, configStore: new FixedConfigStore(database));
        int edits = 0;
        string phase = archiveMode ? "Preparing archive backup..." : "Copying files...";
        var run = await service.RunBackupAsync(project, destination, isAuto: false,
            useArchiveMode: archiveMode, fullSnapshotHash: false,
            progressCallback: (_, current, _) =>
            {
                if (current != phase || Interlocked.Increment(ref edits) != 1)
                    return;
                File.WriteAllBytes(file, changed);
                File.SetLastWriteTimeUtc(file, timestamp);
            });

        Assert.Equal(1, edits);
        Assert.False(run.Cancelled);
        Assert.True(run.BackupId > 0);
        Backup backup = repo.GetBackupById(run.BackupId)!;
        string expected = Convert.ToHexString(SHA256.HashData(original));
        Assert.Equal(expected, Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId)).HashSha256);
        Assert.Equal(0, await new SnapshotService(repo, new HashService()).HashMissingFilesAsync(project, backup.SnapshotId));
        var verification = Assert.IsType<VerifyResult>(await new VerifyService(repo, new HashService()).VerifyStoredBackupAsync(backup, destination));
        Assert.Equal(0, verification.Passed);
        Assert.Equal("hash-mismatch", Assert.Single(verification.Failures).Reason);
        Assert.Equal(expected, Assert.Single(repo.GetFilesForSnapshot(backup.SnapshotId)).HashSha256);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("changed-before")]
    [InlineData("changed-during")]
    [InlineData("io")]
    [InlineData("denied")]
    public async Task UnavailableOrChangedSourceCannotManufactureReference(string fault)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string file = Path.Combine(source, "generation.bin");
        File.WriteAllBytes(file, "original"u8.ToArray());
        var repo = TestRepository.Create(Path.Combine(root.Path, "qa.db"));
        int projectId = TestRepository.AddProject(repo, "Missing reference QA", source, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        int snapshotId = await new SnapshotService(repo, new HashService()).CreateSnapshotAsync(project, fullHash: true, hashNow: false);
        Assert.True(string.IsNullOrWhiteSpace(Assert.Single(repo.GetFilesForSnapshot(snapshotId)).HashSha256));
        if (fault == "missing")
            File.Delete(file);
        else if (fault == "changed-before")
            File.AppendAllText(file, "changed");

        var hasher = new CallbackHashService(async (path, token) =>
        {
            if (fault == "io")
                throw new IOException("Injected source read failure");
            if (fault == "denied")
                throw new UnauthorizedAccessException("Injected source access denial");
            string hash = await new HashService().Sha256Async(path, token);
            if (fault == "changed-during")
                File.AppendAllText(path, "changed");
            return hash;
        });

        Assert.Equal(0, await new SnapshotService(repo, hasher).HashMissingFilesAsync(project, snapshotId));
        Assert.True(string.IsNullOrWhiteSpace(Assert.Single(repo.GetFilesForSnapshot(snapshotId)).HashSha256));
        Assert.Equal(fault is "missing" or "changed-before" ? 0 : 1, hasher.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeferredHasherCannotOverwriteReferenceAfterConcurrentPublication(bool publishBackup)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path, "destination")).FullName;
        string database = Path.Combine(root.Path, "qa.db");
        const string name = "generation.bin";
        string file = Path.Combine(source, name);
        File.WriteAllBytes(file, "original"u8.ToArray());
        var repo = TestRepository.Create(database);
        int projectId = TestRepository.AddProject(repo, "Publication race QA", source, preset: string.Empty);
        Project project = repo.GetProjectById(projectId)!;
        int snapshotId = await new SnapshotService(repo, new HashService()).CreateSnapshotAsync(project, fullHash: true, hashNow: false);
        Assert.True(string.IsNullOrWhiteSpace(Assert.Single(repo.GetFilesForSnapshot(snapshotId)).HashSha256));
        string competingHash = Convert.ToHexString(SHA256.HashData("earlier-independent-reference"u8));
        // This runs after the service's initial missing-hash and backup checks,
        // but before the deferred writer opens its final SQL transaction.
        var hasher = new CallbackHashService(async (path, token) =>
        {
            string hash = await new HashService().Sha256Async(path, token);
            if (publishBackup)
                Assert.True(repo.CreateBackup(projectId, snapshotId, "manual", 8, "backup", destination, "QA") > 0);
            else
                Assert.Equal(1, repo.UpdateMissingFileHashesBeforeBackup(snapshotId, [(name, competingHash)]));
            return hash;
        });

        Assert.Equal(0, await new SnapshotService(repo, hasher).HashMissingFilesAsync(project, snapshotId));
        Assert.Equal(1, hasher.Calls);
        string reference = Assert.Single(repo.GetFilesForSnapshot(snapshotId)).HashSha256;
        if (publishBackup)
            Assert.True(string.IsNullOrWhiteSpace(reference));
        else
            Assert.Equal(competingHash, reference);
    }

    private sealed class CallbackHashService(Func<string, CancellationToken, Task<string>> callback) : HashService
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);

        public override Task<string> Sha256Async(string file, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _calls);
            return callback(file, ct);
        }
    }

    private sealed class FixedConfigStore(string database) : IAppConfigStore
    {
        private readonly AppConfig _config = new();
        public bool WasConfigMissingOnFirstLoad => false;
        public AppConfig GetSnapshot() => _config;
        public AppConfig Load() => _config;
        public void Save(AppConfig value) { }
        public Task SaveAsync(AppConfig value,CancellationToken ct=default) => Task.CompletedTask;
        public string GetDefaultDbPath() => database;
        public string ResolveDbPath(AppConfig value=null) => database;
    }
}
