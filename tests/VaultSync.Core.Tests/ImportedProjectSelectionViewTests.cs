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
using VaultSync.UI;
using VaultSync.UI.Services;
using VaultSync.UI.ViewModels;
using VaultSync.UI.Views;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection(nameof(AvaloniaHeadlessCollection))]
public sealed class ImportedProjectSelectionViewTests
{
    [Fact]
    public async Task SelectingAnImportedProjectSurvivesOtherListsClearingTheirSelection()
    {
        using var configScope = new TestAppConfigScope();
        using var root = new TempDirectory();
        var source = Directory.CreateDirectory(Path.Combine(root.Path, "sources")).FullName;
        var local = Directory.CreateDirectory(Path.Combine(source, "Local")).FullName;
        var restored = Directory.CreateDirectory(Path.Combine(source, "Restored")).FullName;
        var cfg = new AppConfig { DbPath = Path.Combine(root.Path, "fixture.db"), ProjectsRoot = source };
        AppConfigStore.Save(cfg);
        var repo = TestRepository.Create(cfg.DbPath);
        int remoteId = repo.AddProject(new Project { Name = "Remote acceptance", RootPath = "", Preset = "generic", IsImported = true, NeedsRestore = true });
        int localId = repo.AddProject(new Project { Name = "Local acceptance", RootPath = local, Preset = "generic" });
        int groupedId = repo.AddProject(new Project { Name = "Grouped acceptance", RootPath = restored, Preset = "generic", IsImported = true });
        var group = repo.CreateProjectGroup("Acceptance group");
        Assert.True(repo.SetProjectGroup(groupedId, group.Id));
        using var session = HeadlessUnitTestSession.StartNew(typeof(ProjectsTestApp));
        await session.Dispatch(async () =>
        {
            var previous = LocalizationProvider.Service;
            var localization = new LocalizationService();
            LocalizationProvider.Initialize(localization);
            var vm = new ProjectsViewModel();
            var view = new ProjectsView { DataContext = vm };
            var window = new Window { Width = 1400, Height = 900, Content = view };
            try
            {
                await vm.RefreshAsync(true);
                Assert.Equal(3, vm.Projects.Count);
                window.Show();
                vm.ProjectFolders.Single(x => x.Id == group.Id).IsExpanded = true;
                await Flush();
                var card = view.GetVisualDescendants().OfType<ListBox>().Single(x => x.Name == "ProjectList");
                var groupedList = view.GetVisualDescendants().OfType<ListBox>().Single(x => ReferenceEquals(x.ItemsSource, vm.ProjectFolders.Single(f => f.Id == group.Id).Projects));
                var remote = vm.Projects.Single(x => x.ProjectId == remoteId);
                var grouped = vm.Projects.Single(x => x.ProjectId == groupedId);
                var localProject = vm.Projects.Single(x => x.ProjectId == localId);
                // Select through the actual ListBox selection models, not just the VM.
                foreach (var (list, item) in new[] { (card, remote), (groupedList, grouped), (card, localProject), (card, remote) })
                {
                    list.Selection.Select(list.Items.IndexOf(item));
                    await Flush();
                    Assert.Same(item, vm.SelectedProject);
                    Assert.Same(item, list.SelectedItem);
                    Assert.Null(ReferenceEquals(list, card) ? groupedList.SelectedItem : card.SelectedItem);
                    Assert.Equal(!item.IsImported || item.IsLocalSourceAvailable, vm.OpenFolderCommand.CanExecute(null));
                    Assert.Equal(!item.IsImported || item.IsLocalSourceAvailable, vm.TakeSnapshotCommand.CanExecute(null));
                }
                vm.SelectedProject = grouped;
                await Flush();
                Assert.Same(grouped, groupedList.SelectedItem);
                Assert.Null(card.SelectedItem);
                vm.SelectedProject = null;
                await Flush();
                Assert.Null(groupedList.SelectedItem);
                Assert.Null(card.SelectedItem);
            }
            finally
            {
                window.Close();
                LocalizationProvider.Initialize(previous!);
            }
            return 0;
        }, CancellationToken.None);
    }

    private static async Task Flush()
    {
        await Task.Delay(100);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    public sealed class ProjectsTestApp
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
