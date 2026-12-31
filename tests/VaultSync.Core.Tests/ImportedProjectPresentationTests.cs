using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Data.Sqlite;
using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.Core.Repositories;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.ViewModels;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ImportedProjectPresentationTests
{
    [Fact]
    public void MissingImportedSourceDisablesSnapshotUntilTheFolderIsAvailable()
    {
        using var configScope = new TestAppConfigScope();
        var viewModel = new ProjectsViewModel();
        var project = new ProjectItemViewModel { Name = "Remote", IsImported = true, IsLocalSourceAvailable = false };
        viewModel.SelectedProject = project;
        Assert.False(viewModel.SnapshotCommand.CanExecute(null));
        project.IsLocalSourceAvailable = true;
        Assert.True(viewModel.SnapshotCommand.CanExecute(null));
    }

    [Fact]
    public void RootlessImportedProjectsRemainVisibleAndDistinct()
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        repo.AddProject(new Project { Name = "Remote One", RootPath = "", Preset = "generic", IsImported = true });
        repo.AddProject(new Project { Name = "Remote Two", RootPath = "", Preset = "generic", IsImported = true });
        List<ProjectItemViewModel> items = BuildItems(config, []);
        Assert.Equal(2, items.Count);
        Assert.All(items, item =>
        {
            Assert.True(item.IsImported);
            Assert.True(item.IsRegistered);
            Assert.False(item.IsLocalSourceAvailable);
            Assert.False(string.IsNullOrWhiteSpace(item.SourcePathDisplay));
        });
        Assert.NotEqual(items[0].ProjectId, items[1].ProjectId);
    }

    [Theory]
    [InlineData(false, "Remote")]
    [InlineData(true, "Remote")]
    [InlineData(false, "REMOTE")]
    public void SameNamedUnboundFolderCannotImpersonateImportedProject(bool hasMissingPath, string discoveredName)
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        string originalPath = hasMissingPath ? Path.Combine(root.Path, "unavailable", "Remote") : string.Empty;
        int id = repo.AddProject(new Project { Name = "Remote", RootPath = originalPath, Preset = "generic", IsImported = true, NeedsRestore = true });
        string unrelatedPath = Directory.CreateDirectory(Path.Combine(root.Path, "local", discoveredName)).FullName;

        var item = Assert.Single(BuildItems(config, [new DiscoveredProject(discoveredName, unrelatedPath, null, null)]));

        Assert.Equal(id, item.ProjectId);
        Assert.True(item.IsImported);
        Assert.True(item.IsRegistered);
        Assert.False(item.IsLocalSourceAvailable);
        Assert.Equal(originalPath, item.Path);
        Assert.Equal(originalPath, repo.GetProjectById(id)!.RootPath);
        Assert.True(repo.GetProjectById(id)!.NeedsRestore);
    }

    [Fact]
    public void RegisteredLocalPathTakesPrecedenceOverAnImportedNameCollision()
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        int importedId = repo.AddProject(new Project { Name = "Remote", RootPath = "", Preset = "generic", IsImported = true });
        string localPath = Directory.CreateDirectory(Path.Combine(root.Path, "Remote")).FullName;
        int localId = repo.AddProject(new Project { Name = "Local alias", RootPath = localPath, Preset = "generic" });

        var items = BuildItems(config, [new DiscoveredProject("Remote", localPath, null, null)]);

        Assert.Equal(2, items.Count);
        Assert.Contains(items, item => item.ProjectId == localId && !item.IsImported && item.IsLocalSourceAvailable);
        Assert.Contains(items, item => item.ProjectId == importedId && item.IsImported && !item.IsLocalSourceAvailable);
    }

    [Fact]
    public void RootlessImportedProjectsWithCaseDistinctNamesKeepTheirOwnIdentity()
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        int first = repo.AddProject(new Project { Name = "Remote", RootPath = "", Preset = "generic", IsImported = true });
        int second = repo.AddProject(new Project { Name = "REMOTE", RootPath = "", Preset = "generic", IsImported = true });

        var items = BuildItems(config, []);

        Assert.Equal(2, items.Count);
        Assert.Contains(items, item => item.ProjectId == first && item.Name == "Remote" && item.IsImported);
        Assert.Contains(items, item => item.ProjectId == second && item.Name == "REMOTE" && item.IsImported);
    }

    [Fact]
    public void LinuxCaseDistinctPathsCannotImpersonateMissingImportedSource()
    {
        // This fixture requires the Linux case-sensitive filesystem contract.
        if (!OperatingSystem.IsLinux())
            return;

        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        string registeredPath = Path.Combine(root.Path, "Remote");
        string unrelatedPath = Directory.CreateDirectory(Path.Combine(root.Path, "REMOTE")).FullName;
        Assert.False(Directory.Exists(registeredPath));
        int id = repo.AddProject(new Project { Name = "Remote", RootPath = registeredPath, Preset = "generic", IsImported = true });

        var item = Assert.Single(BuildItems(config, [new DiscoveredProject("REMOTE", unrelatedPath, null, null)]));

        Assert.Equal(id, item.ProjectId);
        Assert.Equal(registeredPath, item.Path);
        Assert.True(item.IsImported);
        Assert.False(item.IsLocalSourceAvailable);
    }

    [Fact]
    public void LinuxHiddenPathDoesNotHideCaseDistinctImportedSource()
    {
        if (!OperatingSystem.IsLinux())
            return;

        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        string registeredPath = Directory.CreateDirectory(Path.Combine(root.Path, "Remote")).FullName;
        string hiddenPath = Directory.CreateDirectory(Path.Combine(root.Path, "REMOTE")).FullName;
        config.Behavior.HiddenProjectPaths.Add(hiddenPath);
        int id = repo.AddProject(new Project { Name = "Imported", RootPath = registeredPath, Preset = "generic", IsImported = true });

        var item = Assert.Single(BuildItems(config,
            [new DiscoveredProject("Remote", registeredPath, null, null),
             new DiscoveredProject("REMOTE", hiddenPath, null, null)]));

        Assert.Equal(id, item.ProjectId);
        Assert.Equal(registeredPath, item.Path);
        Assert.True(item.IsImported);
        Assert.True(item.IsLocalSourceAvailable);
        Assert.True(Directory.Exists(hiddenPath));
    }

    [Fact]
    public void SelectionRestorePrefersExactRegisteredName()
    {
        using var configScope = new TestAppConfigScope();
        var viewModel = new ProjectsViewModel();
        var first = new ProjectItemViewModel { Name = "REMOTE", ProjectId = 1, IsImported = true };
        var second = new ProjectItemViewModel { Name = "Remote", ProjectId = 2, IsImported = true };
        viewModel.Projects.Add(first);
        viewModel.Projects.Add(second);
        typeof(ProjectsViewModel).GetField("_lastSelectedProjectName", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(viewModel, second.Name);
        typeof(ProjectsViewModel).GetMethod("RestoreProjectSelection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, [false]);

        Assert.Same(second, viewModel.SelectedProject);
    }

    [Fact]
    public void DelayedHistoryForCaseDistinctNameCannotPopulateAnotherProject()
    {
        using var configScope = new TestAppConfigScope();
        var viewModel = new ProjectsViewModel();
        var selected = new ProjectItemViewModel { Name = "REMOTE", ProjectId = 2, IsImported = true, IsRegistered = true };
        // Set the backing field to isolate the completion callback from asynchronous
        // database loading and deliberately reuse the current refresh token.
        typeof(ProjectsViewModel).GetField("_selectedProject", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(viewModel, selected);
        int token = (int)typeof(ProjectsViewModel).GetField("_selectedProjectHistoryToken", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(viewModel)!;
        var history = new List<ProjectSnapshotViewModel> { new(DateTime.UtcNow, 42) };

        typeof(ProjectsViewModel).GetMethod("ApplySnapshotHistory", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, [token, "Remote", history]);

        Assert.False(selected.SnapshotHistoryLoaded);
        Assert.Equal(0, selected.SizeBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollidingFolderCannotChangeStoredIdentityHistoryOrSourceActions(bool sourceAvailable)
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        string originalPath = Path.Combine(root.Path, "registered");
        if (sourceAvailable)
            Directory.CreateDirectory(originalPath);
        string otherPath = Directory.CreateDirectory(Path.Combine(root.Path, "Remote")).FullName;
        string witness = Path.Combine(otherPath, "witness.txt");
        File.WriteAllText(witness, "unrelated data");
        const string externalId = "imported-project-identity";
        int id = repo.AddProject(new Project
        {
            Name = "Remote", RootPath = originalPath, Preset = "generic", IsImported = true,
            ExternalId = externalId, NeedsRestore = !sourceAvailable, Tags = "imported-tag"
        });
        int snapshot = repo.CreateSnapshot(id, 1, 73);
        var discovered = new DiscoveredProject[] { new("Remote", otherPath, null, null) };

        for (int refresh = 0; refresh < 2; refresh++)
        {
            var item = Assert.Single(BuildItems(config, discovered));
            Assert.Equal(id, item.ProjectId);
            Assert.Equal(externalId, item.ExternalId);
            Assert.Equal(originalPath, item.Path);
            Assert.Equal(sourceAvailable, item.IsLocalSourceAvailable);
            Assert.True(item.IsImported);
            Assert.Equal("imported-tag", item.TagsCsv);
            var vm = new ProjectsViewModel { SelectedProject = item };
            Assert.Equal(sourceAvailable, vm.SnapshotCommand.CanExecute(null));
            Assert.Equal(sourceAvailable, vm.OpenFolderCommand.CanExecute(null));
        }

        var stored = repo.GetProjectById(id)!;
        Assert.Equal(originalPath, stored.RootPath);
        Assert.Equal(externalId, stored.ExternalId);
        Assert.Equal(!sourceAvailable, stored.NeedsRestore);
        Assert.Equal("imported-tag", stored.Tags);
        Assert.True(stored.IsImported);
        Assert.Equal(id, repo.GetSnapshotById(snapshot)!.ProjectId);
        Assert.Equal("unrelated data", File.ReadAllText(witness));
    }

    [Fact]
    public void RestoreRetainsOriginAndMergesDiscoveryByPathDespiteDifferentFolderName()
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        var config = new AppConfig { DbPath = Path.Combine(root.Path, "vault.db"), ProjectsRoot = root.Path };
        var repo = TestRepository.Create(config.DbPath);
        int id = repo.AddProject(new Project { Name = "Remote Project", RootPath = "", Preset = "generic", IsImported = true, NeedsRestore = true });
        string local = Directory.CreateDirectory(Path.Combine(root.Path, "Restored-folder")).FullName;
        Assert.True(repo.UpdateProjectPath("Remote Project", local, out _));
        repo.UpdateProjectNeedsRestore(id, false);
        List<ProjectItemViewModel> items = BuildItems(config, [new DiscoveredProject("Restored-folder", local, null, null)]);
        var item = Assert.Single(items);
        Assert.Equal("Remote Project", item.Name);
        Assert.Equal(id, item.ProjectId);
        Assert.True(item.IsImported);
        Assert.True(item.IsLocalSourceAvailable);
        Assert.Equal(local, item.SourcePathDisplay);
        Assert.False(repo.GetProjectById(id)!.NeedsRestore);
    }

    [Fact]
    public void AdditiveSchemaUpgradePreservesLocalProjectIdentityWithoutInferringImportFromRestoreFlag()
    {
        using var root = new TempDirectory();
        string dbPath = Path.Combine(root.Path, "vault.db");
        var repo = TestRepository.Create(dbPath);
        int id = repo.AddProject(new Project { Name = "Local", RootPath = root.Path, Preset = "generic", NeedsRestore = true });
        using (var connection = new SqliteConnection($"Data Source={dbPath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "ALTER TABLE projects DROP COLUMN is_imported";
            command.ExecuteNonQuery();
        }
        repo.EnsureSchema();
        var project = repo.GetProjectById(id)!;
        Assert.Equal("Local", project.Name);
        Assert.Equal(root.Path, project.RootPath);
        Assert.True(project.NeedsRestore);
        Assert.False(project.IsImported);
    }

    [Fact]
    public void TwoLocationsKeepUnrelatedNamesDistinctAndPreferTheRegisteredPath()
    {
        using var scope = new TestAppConfigScope();
        string dir = scope.ConfigDirectory;
        string a = Directory.CreateDirectory(Path.Combine(dir, "a", "App")).FullName;
        string b = Directory.CreateDirectory(Path.Combine(dir, "b", "App")).FullName;
        var config = new AppConfig
        {
            DbPath = Path.Combine(dir, "vault.db"),
            ProjectRoots = [
                new() { Id = "a", Name = "Disk A", Path = Path.GetDirectoryName(a)! },
                new() { Id = "b", Name = "Disk B", Path = Path.GetDirectoryName(b)! }]
        };
        var repo = TestRepository.Create(config.DbPath);
        int id = TestRepository.AddProject(repo, "App", b);
        var items = BuildItems(config, [
            new DiscoveredProject("App", a, null, null) { RootId = "a" },
            new DiscoveredProject("App", b, null, null) { RootId = "b" }]);
        Assert.Equal(2, items.Count);
        Assert.Contains(items, p => p.ProjectId == id && p.Path == b && p.Name == "App");
        Assert.Contains(items, p => p.ProjectId == 0 && p.Path == a && p.Name != "App" && p.LocationName == "Disk A");
    }

    private static List<ProjectItemViewModel> BuildItems(AppConfig config, IReadOnlyList<DiscoveredProject> sources)
    {
        var viewModel = new ProjectsViewModel();
        var method = typeof(ProjectsViewModel).GetMethod("BuildProjectItems", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return Assert.IsType<List<ProjectItemViewModel>>(method.Invoke(viewModel, [config, sources]));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void HistoricalRecoveryRequiresImportedOnlyHistoryAndAnUnavailableSource(
        bool hasLocalBackup, bool sourceExists, bool expected)
    {
        using var root = new TempDirectory();
        var repo = TestRepository.Create(Path.Combine(root.Path, "vault.db"));
        string path = Path.Combine(root.Path, "Source");
        if (sourceExists) Directory.CreateDirectory(path);
        int id = TestRepository.AddProject(repo, "Historical", path);
        int snapshot = repo.CreateSnapshot(id, 0, 0);
        repo.CreateBackupFromMetadata("remote", id, snapshot, DateTime.UtcNow, "manual", 0, "remote/backup", "", "", false, true);
        if (hasLocalBackup) repo.CreateBackup(id, snapshot, "manual", 0, "local/backup", "", "");
        repo.ReconcileHistoricalImportedProjectOrigins();
        repo.ReconcileHistoricalImportedProjectOrigins();
        Assert.Equal(expected, repo.GetProjectById(id)!.IsImported);
    }
}
