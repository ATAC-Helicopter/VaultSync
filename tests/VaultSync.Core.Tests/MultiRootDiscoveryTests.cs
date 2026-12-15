using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class MultiRootDiscoveryTests
{
    private static ProjectRootConfig Root(string path) => new() { Name = "Dev", Path = path };

    [Fact]
    public async Task RemovalSurvivesStaleSaveAndKeepsOriginalConfig()
    {
        using var scope = new TestAppConfigScope();
        var path = Path.Combine(scope.ConfigDirectory, "Dev");
        AppConfigStore.Save(new AppConfig { ProjectsRoot = path });
        var stale = AppConfigStore.Load();
        var legacy = Assert.Single(stale.GetProjectRoots());
        Assert.Equal(legacy.Id, Assert.Single(AppConfigStore.Load().GetProjectRoots()).Id);
        await AppConfigStore.UpdateProjectRootsAsync([legacy, Root(scope.ConfigDirectory)], 0);
        var edited = AppConfigStore.Load();
        Assert.Equal(path, edited.ProjectsRoot);
        Assert.Equal(2, edited.ProjectRoots!.Count);
        await AppConfigStore.UpdateProjectRootsAsync([], edited.ProjectRootsRevision);
        AppConfigStore.Save(stale);
        var current = AppConfigStore.Load();
        Assert.Empty(current.ProjectRoots!);
        Assert.Equal(string.Empty, current.ProjectsRoot);
        Assert.Empty((await new ProjectDiscoveryService().ScanAsync(current)).Roots);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AppConfigStore.UpdateProjectRootsAsync([legacy], edited.ProjectRootsRevision));
        Assert.True(File.Exists(Path.Combine(scope.ConfigDirectory, "appsettings.before-project-roots.json")));
    }

    [Fact]
    public void ExplicitEmptyWinsRegardlessOfKeyOrder()
    {
        var config = JsonSerializer.Deserialize<AppConfig>("""{"ProjectRoots":[],"ProjectsRoot":"/old"}""")!;
        Assert.Empty(config.GetProjectRoots());
        Assert.Equal(string.Empty, config.ProjectsRoot);
    }

    [Fact]
    public void RejectsInvalidEdits()
    {
        using var scope = new TestAppConfigScope();
        var root = Root(scope.ConfigDirectory) with { IsDefault = true };
        void Reject(params ProjectRootConfig[] roots) =>
            Assert.Throws<InvalidDataException>(() => new AppConfig { ProjectRoots = [.. roots] }.GetProjectRoots());
        Reject(root, root with { IsDefault = false });
        Reject(root, root with { Id = "other" });
        Reject(root with { Enabled = false });
        Reject(root with { Path = "relative" });
    }

    [Fact]
    public async Task KeepsNamesSeparateAndIsolatesOfflineRoots()
    {
        using var temp = new TempDirectory();
        var first = Root(Path.Combine(temp.Path, "a"));
        var second = Root(Path.Combine(temp.Path, "b"));
        Directory.CreateDirectory(Path.Combine(first.Path, "same", "nested"));
        Directory.CreateDirectory(Path.Combine(second.Path, "same"));
        var config = new AppConfig { ProjectRoots = [
            second with { SortOrder = 2 }, first, Root(Path.Combine(temp.Path, "offline")),
            Root(temp.Path) with { Enabled = false }, Root(first.Path) with { SortOrder = 3 }] };
        var scan = await new ProjectDiscoveryService().ScanAsync(config);
        Assert.Equal(new[] { first.Id, second.Id }, scan.Projects.Select(p => p.RootId));
        Assert.All(scan.Projects, p => Assert.Equal("same", p.Name));
        Assert.Equal(4, scan.Roots.Count);
        Assert.Equal(RootScanState.Offline, scan.Roots[1].State);
    }

    [Fact]
    public async Task DirectoryAliasKeepsFirstObservation()
    {
        if (OperatingSystem.IsWindows()) return;
        using var temp = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(temp.Path, "src", "app")).FullName;
        Directory.CreateDirectory(Path.Combine(temp.Path, "other"));
        Directory.CreateSymbolicLink(Path.Combine(temp.Path, "other", "alias"), source);
        var scan = await new ProjectDiscoveryService().ScanAsync(new AppConfig { ProjectRoots = [
            Root(Path.GetDirectoryName(source)!), Root(Path.Combine(temp.Path, "other"))] });
        var project = Assert.Single(scan.Projects);
        Assert.Equal(source, project.Path);
        Assert.NotNull(project.Identity);
    }

    private sealed class AliasIdentity(string first, string second) : IFilesystemIdentityService
    {
        public DirectoryIdentity? Observe(string directory) =>
            directory == first || directory == second ? new DirectoryIdentity(17, 91) : null;
    }

    [Fact]
    public void PhysicalOverlapBlocksMissingSuffixInEitherDirection()
    {
        using var temp = new TempDirectory();
        string first = Path.Combine(temp.Path, "a");
        string second = Path.Combine(temp.Path, "b");
        var identity = new AliasIdentity(first, second);
        string child = Path.Combine(second, "future", "backups");
        Assert.Throws<InvalidOperationException>(() => BackupSafetyService.EnsurePhysicalSeparation(first, child, identity));
        Assert.Throws<InvalidOperationException>(() => BackupSafetyService.EnsurePhysicalSeparation(child, first, identity));
    }

    [Fact]
    public async Task DiscoveryIncludesEnabledNonDefaultRoots()
    {
        using var temp = new TempDirectory();
        var primary = Root(Path.Combine(temp.Path, "a")) with { IsDefault = true };
        var other = Root(Path.Combine(temp.Path, "b"));
        Directory.CreateDirectory(Path.Combine(primary.Path, "app"));
        Directory.CreateDirectory(Path.Combine(other.Path, "app"));
        var result = await new ProjectDiscoveryService().DiscoverAsync(new AppConfig { ProjectRoots = [other, primary] });
        Assert.Equal(new[] { other.Id, primary.Id }, result.Select(item => item.RootId));
    }

    [Fact]
    public async Task CancellationIsNotAnEmptyScan()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ProjectDiscoveryService().ScanAsync(new AppConfig { ProjectRoots = [] }, new CancellationToken(true)));
    }
}
