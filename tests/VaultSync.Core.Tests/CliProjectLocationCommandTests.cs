#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.CLI.Commands;
using VaultSync.Core.Config;
using VaultSync.Core.Repositories;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection("CLI console output")]
public sealed class CliProjectLocationCommandTests
{
    [Fact]
    public async Task RootsCanBeReorderedDisabledAndRemovedWithoutMovingProjects()
    {
        using var scope = new TestAppConfigScope();
        string first = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "first")).FullName;
        string second = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "second")).FullName;
        string project = Directory.CreateDirectory(Path.Combine(first, "Game")).FullName;
        File.WriteAllText(Path.Combine(project, "source.txt"), "keep");
        AppConfigStore.Save(new AppConfig { ProjectRoots = [] });

        await EditRoot("add", first);
        await EditRoot("add", second);
        var roots = AppConfigStore.Load().GetProjectRoots().ToArray();
        Assert.True(roots[0].IsDefault);
        Assert.Equal(first, roots[0].Path);
        Assert.Equal(second, roots[1].Path);

        await EditRoot("update", roots[1].Id, name: "Workspace", order: 0);
        await EditRoot("set-default", roots[1].Id);
        await EditRoot("disable", roots[0].Id);
        var reordered = AppConfigStore.Load().GetProjectRoots().ToArray();
        Assert.Equal("Workspace", reordered[0].Name);
        Assert.True(reordered[0].IsDefault);
        Assert.False(reordered[1].Enabled);
        await EditRoot("enable", roots[0].Id);
        Assert.True(AppConfigStore.Load().GetProjectRoots()[1].Enabled);

        Assert.Equal(0, await RunRoot(new RootSettings { Action = "list" }));
        Assert.Equal(0, await RunRoot(new RootSettings { Action = "list", Json = true }));
        Assert.Equal(0, await RunRoot(new RootSettings { Action = "check", Json = true }));
        Directory.Move(second, second + "-offline");
        Assert.Equal(2, await RunRoot(new RootSettings { Action = "check" }));

        await EditRoot("remove", roots[0].Id);
        Assert.Equal(roots[1].Id, Assert.Single(AppConfigStore.Load().GetProjectRoots()).Id);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(project, "source.txt")));
        await Assert.ThrowsAsync<ArgumentException>(() => EditRoot("enable", roots[0].Id));
        await Assert.ThrowsAsync<ArgumentException>(() => RunRoot(new RootSettings { Action = "remove" }));
    }

    [Fact]
    public async Task DiscoverySelectsAnEnabledRootAndReportsAnOfflineOverride()
    {
        using var scope = new TestAppConfigScope();
        string primary = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "first")).FullName;
        string secondary = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "second")).FullName;
        Directory.CreateDirectory(Path.Combine(secondary, "Game Two"));
        var first = new ProjectRootConfig { Path = primary, Name = "First", IsDefault = true };
        var second = new ProjectRootConfig { Path = secondary, Name = "Second", SortOrder = 1 };
        AppConfigStore.Save(new AppConfig { ProjectRoots = [first, second] });

        var command = new DiscoverProjectsCommand();
        Assert.Equal(0, await command.ExecuteAsync(null!, new DiscoverProjectsSettings { RootId = second.Id }, default));
        Assert.Equal(0, await command.ExecuteAsync(null!, new DiscoverProjectsSettings { OverrideRoot = primary }, default));
        Assert.Equal(2, await command.ExecuteAsync(null!, new DiscoverProjectsSettings
        {
            OverrideRoot = Path.Combine(scope.ConfigDirectory, "missing"),
            Json = true
        }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => command.ExecuteAsync(null!,
            new DiscoverProjectsSettings { RootId = first.Id, OverrideRoot = secondary }, default));
        await EditRoot("disable", second.Id);
        await Assert.ThrowsAsync<ArgumentException>(() => command.ExecuteAsync(null!,
            new DiscoverProjectsSettings { RootId = second.Id }, default));
    }

    [Fact]
    public async Task RelocatePreviewAndCancellationLeaveTheOriginalRegistrationAndHistory()
    {
        using var scope = new TestAppConfigScope();
        string database = Path.Combine(scope.ConfigDirectory, "test.db");
        string original = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "source")).FullName;
        string replacement = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "replacement")).FullName;
        var repo = TestRepository.Create(database);
        int projectId = TestRepository.AddProject(repo, "Game", original);
        int snapshot = repo.CreateSnapshot(projectId, 0, 0);
        var command = new RelocateCommand();
        var request = new RelocateSettings { Db = database, PathArg = replacement, ProjectId = projectId };
        Assert.Equal(0, await command.ExecuteAsync(null!, request, default));
        Assert.Equal(original, repo.GetProjectById(projectId)!.RootPath);
        var confirmed = new RelocateSettings { Db = database, PathArg = replacement, ProjectId = projectId, Yes = true };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await command.ExecuteAsync(null!, confirmed, new CancellationToken(canceled: true)));
        Assert.Equal(original, repo.GetProjectById(projectId)!.RootPath);

        Assert.Equal(0, await command.ExecuteAsync(null!, confirmed, default));
        Assert.Equal(replacement, repo.GetProjectById(projectId)!.RootPath);
        Assert.NotNull(repo.GetSnapshotById(snapshot));
        Assert.True(Directory.Exists(original));
    }

    [Fact]
    public async Task WatchPreviewValidatesTheSourceWithoutStartingSnapshots()
    {
        using var scope = new TestAppConfigScope();
        string database = Path.Combine(scope.ConfigDirectory, "watch.db");
        string projectRoot = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "source")).FullName;
        var repo = TestRepository.Create(database);
        int project = TestRepository.AddProject(repo, "Game", projectRoot);
        var preview = new WatchSettings { ProjectName = "Game", DbPath = database, DryRun = true };
        Assert.Equal(0, await WatchCommand.RunAsync(preview, default));
        Assert.Equal(130, await WatchCommand.RunAsync(preview, new CancellationToken(canceled: true)));
        Assert.Equal(2, await WatchCommand.RunAsync(new WatchSettings
        {
            ProjectName = "Game", DbPath = database, DryRun = true, Verify = true
        }, default));
        Assert.Equal(1, await WatchCommand.RunAsync(new WatchSettings
        {
            ProjectName = "Game", DbPath = database + ".missing", DryRun = true
        }, default));
        Assert.Equal(2, await WatchCommand.RunAsync(new WatchSettings
        {
            ProjectName = "Unknown", DbPath = database, DryRun = true
        }, default));
        Directory.Move(projectRoot, projectRoot + "-offline");
        Assert.Equal(2, await WatchCommand.RunAsync(preview, default));
        Assert.False(File.Exists(database + ".missing"));
        Assert.Empty(repo.GetSnapshotsForProject(project));
    }

    [Fact]
    public async Task WatchSnapshotsADisposableSourceAndStopsOnCancellation()
    {
        using var scope = new TestAppConfigScope();
        string database = Path.Combine(scope.ConfigDirectory, "watch.db");
        string source = Directory.CreateDirectory(Path.Combine(scope.ConfigDirectory, "source")).FullName;
        string file = Path.Combine(source, "file.txt");
        File.WriteAllText(file, "original");
        var repo = TestRepository.Create(database);
        int project = TestRepository.AddProject(repo, "Game", source);
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Task<int> watch = WatchCommand.RunAsync(new WatchSettings
        {
            ProjectName = "Game", DbPath = database, DebounceMs = 100
        }, lifetime.Token);
        try
        {
            await WaitForSnapshotsAsync(repo, project, 1, lifetime.Token);
            File.WriteAllText(file, "changed file contents");
            await WaitForSnapshotsAsync(repo, project, 2, lifetime.Token);
        }
        finally
        {
            lifetime.Cancel();
            Assert.Equal(130, await watch.WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }

    private static async Task WaitForSnapshotsAsync(SqliteRepository repo,
        int project, int count, CancellationToken ct)
    {
        while (repo.GetSnapshotsForProject(project).Count() < count)
            await Task.Delay(50, ct);
    }

    private static Task<int> RunRoot(RootSettings settings) => new RootCommand().ExecuteAsync(null!, settings, default);

    private static async Task EditRoot(string action, string value, string? name = null, int? order = null)
    {
        Assert.Equal(0, await RunRoot(new RootSettings { Action = action, Value = value, Name = name, Order = order }));
    }
}
