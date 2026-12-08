using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Models;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class StoredZipIndependentQaTests
{
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MixedPayloadReportsExactFailures(bool zipFormat)
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path,"source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path,"destination")).FullName;
        string folder = Directory.CreateDirectory(Path.Combine(destination,"backup")).FullName;
        var repo = TestRepository.Create(Path.Combine(root.Path,"db.sqlite"));
        int project = TestRepository.AddProject(repo,"QA",source);
        int snapshot = repo.CreateSnapshot(project,DateTime.UtcNow.Ticks,12);
        string expected = Hash("good"u8.ToArray());
        repo.InsertFiles(snapshot,[
            new FileEntry("valid.txt",4,DateTime.UtcNow,expected),
            new FileEntry("modified.txt",4,DateTime.UtcNow,expected),
            new FileEntry("missing.txt",4,DateTime.UtcNow,expected)]);
        if (zipFormat)
        {
            using var archive = ZipFile.Open(Path.Combine(folder,BackupArchiveCryptoService.PlainArchiveFileName),ZipArchiveMode.Create);
            using (var s = archive.CreateEntry("valid.txt").Open()) s.Write("good"u8);
            using (var s = archive.CreateEntry("modified.txt").Open()) s.Write("evil"u8);
        }
        else
        {
            File.WriteAllBytes(Path.Combine(folder,"valid.txt"),"good"u8.ToArray());
            File.WriteAllBytes(Path.Combine(folder,"modified.txt"),"evil"u8.ToArray());
        }
        var backup = new Backup { ProjectId=project,SnapshotId=snapshot,Path="backup" };
        var result = Assert.IsType<VerifyResult>(await new VerifyService(repo,new HashService()).VerifyStoredBackupAsync(backup,destination));
        Assert.Equal(3,result.Checked);
        Assert.Equal(1,result.Passed);
        Assert.Equal(2,result.Failures.Count);
        Assert.Contains(result.Failures,x=>x.RelPath=="missing.txt" && x.Reason=="missing");
        Assert.Contains(result.Failures,x=>x.RelPath=="modified.txt" && x.Reason=="hash-mismatch" && x.Actual==Hash("evil"u8.ToArray()));
    }

    [Fact]
    public async Task RejectsInvalidMetadataAndDefersEncryptedVerification()
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path,"source")).FullName;
        string destination = Directory.CreateDirectory(Path.Combine(root.Path,"destination")).FullName;
        Directory.CreateDirectory(Path.Combine(destination,"backup"));
        var repo = TestRepository.Create(Path.Combine(root.Path,"db.sqlite"));
        int project = TestRepository.AddProject(repo,"QA",source);
        int snapshot = repo.CreateSnapshot(project,DateTime.UtcNow.Ticks,4);
        repo.InsertFiles(snapshot,[new FileEntry("valid.txt",4,DateTime.UtcNow,Hash("good"u8.ToArray()))]);
        var service = new VerifyService(repo,new HashService());
        var backup = new Backup { ProjectId=project,SnapshotId=snapshot,Path="backup" };
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.VerifyStoredBackupAsync(backup with { SnapshotId=int.MaxValue },destination));
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.VerifyStoredBackupAsync(backup with { ProjectId=int.MaxValue },destination));
        await Assert.ThrowsAsync<DirectoryNotFoundException>(()=>service.VerifyStoredBackupAsync(backup with { Path="absent" },destination));
        Assert.Null(await service.VerifyStoredBackupAsync(backup with { IsEncrypted=true },destination));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>service.VerifyStoredBackupAsync(backup,destination,cancelled.Token));
    }
}
