using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Services;
using VaultSync.UI.ViewModels;
using VaultSync.UI.Views;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ProjectListSelectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectionAcrossIndependentListsDoesNotClearOrRetargetDetails(bool filterFirst)
    {
        using var root = new TempDirectory();
        using var configScope = new TestAppConfigScope();
        using var session = HeadlessUnitTestSession.StartNew(typeof(GuideResponsiveLayoutTests.GuideTestApp));
        await session.Dispatch(async () =>
        {
            var previous = LocalizationProvider.Service;
            LocalizationProvider.Initialize(new LocalizationService());
            string sources = Directory.CreateDirectory(Path.Combine(root.Path, "sources")).FullName;
            string local = Directory.CreateDirectory(Path.Combine(sources, "Local")).FullName;
            string restored = Directory.CreateDirectory(Path.Combine(sources, "Restored")).FullName;
            var config = new AppConfig { DbPath = Path.Combine(root.Path, "fixture.db"), ProjectsRoot = sources };
            AppConfigStore.Save(config);
            var repo = TestRepository.Create(config.DbPath);
            int remoteId = repo.AddProject(new Project { Name = "Remote", RootPath = "", Preset = "generic", IsImported = true, NeedsRestore = true });
            int localId = repo.AddProject(new Project { Name = "Local", RootPath = local, Preset = "generic" });
            int restoredId = repo.AddProject(new Project { Name = "Restored", RootPath = restored, Preset = "generic", IsImported = true });
            var group = repo.CreateProjectGroup("Folder");
            Assert.True(repo.SetProjectGroup(restoredId, group.Id));
            var vm = new ProjectsViewModel();
            await vm.RefreshAsync(true);
            var view = new ProjectsView { DataContext = vm };
            var window = new Window { Width = 1200, Height = 800, Content = view };
            try
            {
                window.Show();
                await Flush();
                if (filterFirst)
                {
                    vm.SearchText = "Remote";
                    await Flush();
                    vm.SearchText = "";
                    await Flush();
                }
                vm.ProjectFolders.Single().IsExpanded = true;
                await Flush();
                var ungrouped = view.GetVisualDescendants().OfType<ListBox>().Single(x => x.Name == "ProjectList");
                var grouped = view.GetVisualDescendants().OfType<ListBox>().Single(x => ReferenceEquals(x.ItemsSource, vm.ProjectFolders.Single().Projects));
                var remote = vm.Projects.Single(x => x.ProjectId == remoteId);
                var available = vm.Projects.Single(x => x.ProjectId == restoredId);
                var localItem = vm.Projects.Single(x => x.ProjectId == localId);
                ungrouped.SelectedItem = remote;
                await Flush();
                Assert.Same(remote, vm.SelectedProject);
                Assert.Same(remote, ungrouped.SelectedItem);
                Assert.Null(grouped.SelectedItem);
                Assert.False(vm.OpenFolderCommand.CanExecute(null));
                Assert.False(vm.SnapshotCommand.CanExecute(null));
                grouped.SelectedItem = available;
                await Flush();
                Assert.Same(available, vm.SelectedProject);
                Assert.Same(available, grouped.SelectedItem);
                Assert.Null(ungrouped.SelectedItem);
                Assert.True(vm.OpenFolderCommand.CanExecute(null));
                Assert.True(vm.SnapshotCommand.CanExecute(null));
                ungrouped.SelectedItem = localItem;
                await Flush();
                Assert.Same(localItem, vm.SelectedProject);
                Assert.Null(grouped.SelectedItem);
                Assert.True(vm.SnapshotCommand.CanExecute(null));
                vm.SelectedProject = remote;
                await Flush();
                Assert.Same(remote, vm.SelectedProject);
                Assert.Same(remote, ungrouped.SelectedItem);
                Assert.Null(grouped.SelectedItem);
                Assert.False(vm.SnapshotCommand.CanExecute(null));
                // An explicit VM reset still clears both lists, unlike incidental deselection.
                vm.SelectedProject = null;
                await Flush();
                Assert.Null(vm.SelectedProject);
                Assert.Null(ungrouped.SelectedItem);
                Assert.Null(grouped.SelectedItem);
            }
            finally
            {
                window.Close();
                LocalizationProvider.Initialize(previous!);
            }
            return 0;
        }, CancellationToken.None);
    }

    private static Task Flush() =>
        Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask();
}
