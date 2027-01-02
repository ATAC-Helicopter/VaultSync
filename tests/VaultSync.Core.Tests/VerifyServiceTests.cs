using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Models;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class VerifyServiceTests : IDisposable
{
    private readonly TempDirectory _tempDir = new();

    [Fact]
    public async Task VerifyAsync_WhenHashingIsCancelled_PropagatesCancellation()
    {
        VerificationFixture fixture = CreateFixture();
        var hash = new BlockingHashService();
        var service = new VerifyService(fixture.Repository, hash);
        using var cancellation = new CancellationTokenSource();

        Task<VerifyResult> verification = service.VerifyAsync(
            fixture.Project,
            fixture.Destination,
            percent: 100,
            full: true,
            cancellation.Token);
        await hash.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => verification);
    }

    [Fact]
    public async Task VerifyAsync_WhenHashingFails_ReportsActionableMismatch()
    {
        VerificationFixture fixture = CreateFixture();
        var service = new VerifyService(fixture.Repository, new FailingHashService());

        VerifyResult result = await service.VerifyAsync(
            fixture.Project,
            fixture.Destination,
            percent: 100,
            full: true);

        VerifyMismatch failure = Assert.Single(result.Failures);
        Assert.Equal("data.txt", failure.RelPath);
        Assert.Contains("read failed", failure.Reason, StringComparison.Ordinal);
        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Passed);
    }

    public void Dispose() => _tempDir.Dispose();

    [Theory]
    [InlineData("original", true)]
    [InlineData("changed!", false)]
    public async Task VerifyStoredBackupAsync_ReadsZipEntriesUsingTheBackupSnapshot(string payload, bool valid)
    {
        VerificationFixture fixture = CreateFixture();
        string folder = Path.Combine(fixture.Destination, "backup");
        Directory.CreateDirectory(folder);
        string archive = Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName);
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("data.txt").Open()))
            writer.Write(payload);

        string originalHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("original"u8));
        int selected = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 8);
        fixture.Repository.InsertFiles(selected, [new FileEntry("data.txt", 8, DateTime.UtcNow, originalHash)]);
        int newer = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 3);
        fixture.Repository.InsertFiles(newer, [new FileEntry("new.txt", 3, DateTime.UtcNow, "EXPECTED")]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = selected, Path = "backup" };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));

        Assert.Equal(1, result.Checked);
        Assert.Equal(valid ? 1 : 0, result.Passed);
        if (valid)
            Assert.Empty(result.Failures);
        else
            Assert.Equal("hash-mismatch", Assert.Single(result.Failures).Reason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_ReportsMissingReferenceSeparatelyFromByteMismatch(bool archive)
    {
        VerificationFixture fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        if (archive)
        {
            using var zip = ZipFile.Open(Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName), ZipArchiveMode.Create);
            using var writer = new StreamWriter(zip.CreateEntry("data.txt").Open());
            writer.Write("data");
        }
        else
        {
            File.WriteAllText(Path.Combine(folder, "data.txt"), "data");
        }

        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 4);
        fixture.Repository.InsertFiles(snapshot, [new FileEntry("data.txt", 4, DateTime.UtcNow, "")]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = "backup" };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));

        Assert.Equal(0, result.Passed);
        VerifyMismatch failure = Assert.Single(result.Failures);
        Assert.Equal(VerifyService.MissingReferenceReason, failure.Reason);
        Assert.Null(failure.Expected);
        Assert.NotNull(failure.Actual);
    }

    [Fact]
    public async Task VerifyStoredBackupAsync_TreatsAMatchingSourceNamedDataZipAsARegularFile()
    {
        VerificationFixture fixture = CreateFixture();
        string folder = Path.Combine(fixture.Destination, "backup");
        Directory.CreateDirectory(folder);
        string name = BackupArchiveCryptoService.PlainArchiveFileName;
        byte[] content = "source bytes"u8.ToArray();
        File.WriteAllBytes(Path.Combine(folder, name), content);
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content));
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, content.Length);
        fixture.Repository.InsertFiles(snapshot, [new FileEntry(name, content.Length, DateTime.UtcNow, hash)]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = "backup" };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));

        Assert.Equal(1, result.Passed);
        Assert.Empty(result.Failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_RefusesUnavailableOrOutsideDestination(bool outside)
    {
        var fixture = CreateFixture();
        string path = outside
            ? Directory.CreateDirectory(Path.Combine(_tempDir.Path, "outside")).FullName
            : "missing";
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 0, 0);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = path };

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_RefusesMissingOrForeignSnapshot(bool foreign)
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 0, 0);
        int projectId = foreign
            ? TestRepository.AddProject(fixture.Repository, "Other", Directory.CreateDirectory(Path.Combine(_tempDir.Path, "other")).FullName)
            : fixture.Project.Id;
        var backup = new Backup { ProjectId = projectId, SnapshotId = foreign ? snapshot : int.MaxValue, Path = folder };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_DoesNotClaimEncryptedPayloadWasVerified(bool recordedEncrypted)
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        File.WriteAllBytes(Path.Combine(folder, BackupArchiveCryptoService.EncryptedArchiveFileName), "opaque payload"u8.ToArray());
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 7);
        fixture.Repository.InsertFiles(snapshot, [new FileEntry("data.txt", 7, DateTime.UtcNow, "EXPECTED")]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = folder, IsEncrypted = recordedEncrypted };

        Assert.Null(await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_ReportsMissingAndChangedSiblingsOfARegularDataZip(bool absolute)
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        string name = BackupArchiveCryptoService.PlainArchiveFileName;
        byte[] original = "original"u8.ToArray();
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(original));
        File.WriteAllBytes(Path.Combine(folder, name), original);
        File.WriteAllBytes(Path.Combine(folder, "valid.txt"), original);
        File.WriteAllBytes(Path.Combine(folder, "changed.txt"), "changed!"u8.ToArray());
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 4, 32);
        fixture.Repository.InsertFiles(snapshot, [
            new FileEntry(name, 8, DateTime.UtcNow, hash),
            new FileEntry("valid.txt", 8, DateTime.UtcNow, hash),
            new FileEntry("changed.txt", 8, DateTime.UtcNow, hash),
            new FileEntry("missing.txt", 8, DateTime.UtcNow, hash)]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = absolute ? folder : "backup" };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));
        Assert.Equal(4, result.Checked);
        Assert.Equal(2, result.Passed);
        Assert.Equal(2, result.Failures.Count);
        Assert.Contains(result.Failures, f => f.RelPath == "missing.txt" && f.Reason == "missing" && f.Actual is null);
        Assert.Contains(result.Failures, f => f.RelPath == "changed.txt" && f.Reason == "hash-mismatch" && f.Expected == hash && f.Actual != hash);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyStoredBackupAsync_RejectsMissingFileAndAbsentReferenceInStoredPayload(bool archive)
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        byte[] original = "original"u8.ToArray();
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(original));
        if (archive)
        {
            using var zip = ZipFile.Open(Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName), ZipArchiveMode.Create);
            foreach (string name in new[] { "valid.txt", "no-reference.txt" })
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(original);
            }
        }
        else
        {
            File.WriteAllBytes(Path.Combine(folder, "valid.txt"), original);
            File.WriteAllBytes(Path.Combine(folder, "no-reference.txt"), original);
        }
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 3, 24);
        fixture.Repository.InsertFiles(snapshot, [
            new FileEntry("valid.txt", 8, DateTime.UtcNow, hash.ToLowerInvariant()),
            new FileEntry("no-reference.txt", 8, DateTime.UtcNow, ""),
            new FileEntry("missing.txt", 8, DateTime.UtcNow, hash)]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = "backup" };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));
        Assert.Equal(3, result.Checked);
        Assert.Equal(1, result.Passed);
        Assert.Equal(2, result.Failures.Count);
        Assert.Contains(result.Failures, f => f.RelPath == "missing.txt" && f.Reason == "missing" && f.Actual is null);
        Assert.Contains(result.Failures, f => f.RelPath == "no-reference.txt" && f.Reason == VerifyService.MissingReferenceReason && f.Actual == hash);
    }

    [Fact]
    public async Task VerifyStoredBackupAsync_PropagatesCancellation()
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 8);
        fixture.Repository.InsertFiles(snapshot, [new FileEntry("data.txt", 8, DateTime.UtcNow, "EXPECTED")]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = folder };
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination, cancelled.Token));
    }

    [Fact]
    public async Task VerifyStoredBackupAsync_ReportsLinkedFileAsUnsafeEvenWhenBytesMatch()
    {
        if (OperatingSystem.IsWindows())
            return; // Symlink privileges are not guaranteed on Windows runners.

        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        byte[] original = "original"u8.ToArray();
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(original));
        string outside = Path.Combine(_tempDir.Path, "outside.txt");
        File.WriteAllBytes(outside, original);
        File.CreateSymbolicLink(Path.Combine(folder, "linked.txt"), outside);
        File.WriteAllBytes(Path.Combine(folder, "valid.txt"), original);
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 2, 16);
        fixture.Repository.InsertFiles(snapshot, [
            new FileEntry("linked.txt", 8, DateTime.UtcNow, hash),
            new FileEntry("valid.txt", 8, DateTime.UtcNow, hash)]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = folder };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));

        Assert.Equal(2, result.Checked);
        Assert.Equal(1, result.Passed);
        VerifyMismatch mismatch = Assert.Single(result.Failures);
        Assert.Equal("linked.txt", mismatch.RelPath);
        Assert.Equal("object_unsafe", mismatch.Reason);
        Assert.Equal(hash, mismatch.Expected);
        Assert.Null(mismatch.Actual);
        Assert.Equal(original, File.ReadAllBytes(outside));
    }

    [Fact]
    public async Task VerifyStoredBackupAsync_ReportsUnsupportedZipEntryAsUnreadable()
    {
        var fixture = CreateFixture();
        string folder = Directory.CreateDirectory(Path.Combine(fixture.Destination, "backup")).FullName;
        string archive = Path.Combine(folder, BackupArchiveCryptoService.PlainArchiveFileName);
        byte[] original = "original"u8.ToArray();
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(original));
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("data.txt", CompressionLevel.NoCompression).Open();
            stream.Write(original);
        }
        // Preserve the ZIP directory and name, but make its single entry's
        // compression method unsupported. This is a real unreadable payload.
        byte[] bytes = File.ReadAllBytes(archive);
        Assert.Equal(0x04034b50u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes));
        int central = bytes.AsSpan().IndexOf(new byte[] { 0x50, 0x4b, 0x01, 0x02 });
        Assert.True(central >= 30);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8, 2), 99);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(central + 10, 2), 99);
        File.WriteAllBytes(archive, bytes);
        int snapshot = fixture.Repository.CreateSnapshot(fixture.Project.Id, 1, 8);
        fixture.Repository.InsertFiles(snapshot, [new FileEntry("data.txt", 8, DateTime.UtcNow, hash)]);
        var backup = new Backup { ProjectId = fixture.Project.Id, SnapshotId = snapshot, Path = folder };

        VerifyResult result = Assert.IsType<VerifyResult>(
            await new VerifyService(fixture.Repository, new HashService()).VerifyStoredBackupAsync(backup, fixture.Destination));

        Assert.Equal(1, result.Checked);
        Assert.Equal(0, result.Passed);
        VerifyMismatch mismatch = Assert.Single(result.Failures);
        Assert.Equal("data.txt", mismatch.RelPath);
        Assert.Equal("object_unsafe", mismatch.Reason);
        Assert.Equal(hash, mismatch.Expected);
        Assert.Null(mismatch.Actual);
        Assert.Equal(bytes, File.ReadAllBytes(archive));
    }

    private VerificationFixture CreateFixture()
    {
        string root = Path.Combine(_tempDir.Path, Guid.NewGuid().ToString("N"));
        string source = Path.Combine(root, "source");
        string destination = Path.Combine(root, "destination");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(destination, "data.txt"), "verification payload");

        var repository = TestRepository.Create(Path.Combine(root, "vaultsync.db"));
        int projectId = TestRepository.AddProject(repository, "Verify", source);
        var project = new Project
        {
            Id = projectId,
            Name = "Verify",
            RootPath = source,
            Preset = "dotnet"
        };
        int snapshotId = repository.CreateSnapshot(projectId, DateTime.UtcNow.Ticks, 20);
        repository.InsertFiles(snapshotId, [new FileEntry("data.txt", 20, DateTime.UtcNow, "EXPECTED")]);
        return new VerificationFixture(repository, project, destination);
    }

    private sealed class BlockingHashService : HashService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task<string> Sha256Async(string file, CancellationToken ct = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return string.Empty;
        }
    }

    private sealed class FailingHashService : HashService
    {
        public override Task<string> Sha256Async(string file, CancellationToken ct = default) =>
            throw new IOException("read failed");
    }

    private sealed record VerificationFixture(
        VaultSync.Core.Repositories.SqliteRepository Repository,
        Project Project,
        string Destination);
}
