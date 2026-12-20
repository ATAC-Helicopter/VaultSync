using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ProjectLocationSafetyTests
{
    [Fact]
    public async Task RelocationPreservesHistoryRejectsAnActiveLeaseAndRehashesEqualMetadata()
    {
        using var temp = new TempDirectory();
        using var scope = new TestAppConfigScope();
        var repo = TestRepository.Create(Path.Combine(temp.Path, "test.db"));
        string first = Directory.CreateDirectory(Path.Combine(temp.Path, "first")).FullName;
        string second = Directory.CreateDirectory(Path.Combine(temp.Path, "second")).FullName;
        File.WriteAllText(Path.Combine(first, "app.txt"), "ABC");
        File.WriteAllText(Path.Combine(second, "app.txt"), "DEF");
        File.SetLastWriteTimeUtc(Path.Combine(second, "app.txt"), File.GetLastWriteTimeUtc(Path.Combine(first, "app.txt")));
        var project = repo.GetProjectById(TestRepository.AddProject(repo, "test", first))!;
        var service = new SnapshotService(repo, new HashService());
        int before = await service.CreateSnapshotAsync(project, true);
        using (repo.AcquireSource(project))
            Assert.Throws<IOException>(() => SourceAvailabilityService.Relocate(repo, new AppConfig(), project, second));
        SourceAvailabilityService.Relocate(repo, new AppConfig(), project, second);
        var moved = repo.GetProjectById(project.Id)!;
        Assert.Equal(project with { RootPath = second }, moved);
        Assert.Throws<InvalidOperationException>(() => repo.VerifySource(project));
        int after = await service.CreateSnapshotAsync(moved, false);
        Assert.Equal(2, repo.GetSnapshotsForProject(project.Id).Count());
        Assert.NotEqual(Assert.Single(repo.GetFilesForSnapshot(before)).HashSha256,
            Assert.Single(repo.GetFilesForSnapshot(after)).HashSha256);
    }

    [Fact]
    public void BindOfNestedDirectoryIsInsideSourceEvenWhenTargetIsMissing()
    {
        var mounts = LinuxProjectMount.Parse([
            "1 0 8:1 / / rw - ext4 /dev/test rw",
            @"2 1 8:1 /dev/app/assets /mnt/other\040disk rw - ext4 /dev/test rw"]);
        Assert.True(LinuxProjectMount.Overlaps("/dev/app", "/mnt/other disk/future", mounts));
        Assert.False(LinuxProjectMount.Overlaps("/dev/application", "/mnt/other disk/future", mounts));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("/", "")]
    [InlineData("", "/")]
    [InlineData("/", "/")]
    public void BindOverlapIsIndependentOfTrailingSeparators(string sourceSuffix, string destinationSuffix)
    {
        var mounts = LinuxProjectMount.Parse([
            "1 0 8:1 / / rw - ext4 /dev/test rw",
            @"2 1 8:1 /dev/app/assets /mnt/other\040disk rw - ext4 /dev/test rw"]);
        string source = "/dev/app" + sourceSuffix;
        string destination = "/mnt/other disk/future" + destinationSuffix;
        Assert.True(LinuxProjectMount.Overlaps(source, destination, mounts));
        Assert.True(LinuxProjectMount.Overlaps(destination, source, mounts));
        Assert.False(LinuxProjectMount.Overlaps("/dev/application" + sourceSuffix, destination, mounts));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public void NestedMountsCannotHideOverlapBehindTrailingSeparator(string suffix)
    {
        var mounts = LinuxProjectMount.Parse([
            "1 0 8:1 / / rw - ext4 /dev/test rw",
            "2 1 8:2 /payload /source/attached rw - ext4 /dev/other rw",
            "3 1 8:2 /payload /destination rw - ext4 /dev/other rw"]);
        string source = "/source" + suffix;
        Assert.True(LinuxProjectMount.Overlaps(source, "/destination/future/", mounts));
        Assert.True(LinuxProjectMount.Overlaps("/destination/future/", source, mounts));
        Assert.False(LinuxProjectMount.Overlaps("/source-sibling" + suffix, "/destination/future/", mounts));
    }

    [Fact]
    public void StorageOwnershipSurvivesReopeningAndRejectsAnotherExternalId()
    {
        using var temp = new TempDirectory();
        var repo = TestRepository.Create(Path.Combine(temp.Path, "test.db"));
        var a = repo.GetProjectById(TestRepository.AddProject(repo, "One", temp.Path))!;
        var b = repo.GetProjectById(TestRepository.AddProject(repo, "Two", temp.Path))!;
        var folder = Directory.CreateDirectory(Path.Combine(temp.Path, "storage")).FullName;
        new BackupService(repo).EnsureFolderOwner(a, folder);
        new BackupService(repo).EnsureFolderOwner(a, folder);
        Assert.Throws<InvalidOperationException>(() => new BackupService(repo).EnsureFolderOwner(b, folder));
    }

    [Fact]
    public async Task ReplacementCannotPublishOrPrune()
    {
        using var temp = new TempDirectory();
        using var scope = new TestAppConfigScope();
        var repo = TestRepository.Create(Path.Combine(temp.Path, "test.db"));
        string path = Directory.CreateDirectory(Path.Combine(temp.Path, "source")).FullName;
        var project = repo.GetProjectById(TestRepository.AddProject(repo, "test", path))!;
        var service = new SnapshotService(repo, new HashService());
        int before = await service.CreateSnapshotAsync(project, true);
        Directory.Move(path, path + "-offline");
        Directory.CreateDirectory(path);
        await Assert.ThrowsAsync<IOException>(() => service.CreateSnapshotAsync(project, true, 1));
        Assert.Equal(before, Assert.Single(repo.GetSnapshotsForProject(project.Id)).Id);
    }
}
