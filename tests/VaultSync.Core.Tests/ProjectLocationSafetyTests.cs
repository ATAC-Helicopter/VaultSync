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
