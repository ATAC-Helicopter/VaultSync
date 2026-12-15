using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Platform.Storage;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.UI.Infrastructure;
using VaultSync.UI.ViewModels;

namespace VaultSync.UI;

public sealed class LocationRow(ProjectRootConfig root) : ViewModelBase
{
    private string _path = root.Path;
    private bool _enabled = root.Enabled;
    private bool _isDefault = root.IsDefault;
    private string _status = "";
    public string Id => root.Id;
    public string Name { get; set; } = root.Name;
    public string Path { get => _path; set { if (SetField(ref _path, value)) Status = ""; } }
    public bool Enabled { get => _enabled; set { if (SetField(ref _enabled, value) && !value) IsDefault = false; } }
    public bool IsDefault { get => _isDefault; set => SetField(ref _isDefault, value); }
    public string Status { get => _status; set => SetField(ref _status, value); }
    public ProjectRootConfig ToConfig(int index) => root with
    {
        Name = Name, Path = Path, Enabled = Enabled, IsDefault = IsDefault, SortOrder = index
    };
}

public sealed partial class SettingsViewModel
{
    private long _locationsRevision;
    private bool _editingLocations;
    private string _locationMessage = "";
    public ObservableCollection<LocationRow> Locations { get; } = [];
    public bool EditingLocations { get => _editingLocations; private set => SetField(ref _editingLocations, value); }
    public string LocationMessage { get => _locationMessage; private set => SetField(ref _locationMessage, value); }

    private void LoadLocations(AppConfig config)
    {
        _locationsRevision = config.ProjectRootsRevision;
        EditingLocations = config.ProjectRoots is not null;
        Locations.Clear();
        foreach (var root in config.GetProjectRoots()) Locations.Add(new(root));
        LocationMessage = "";
    }

    public ICommand AddLocation => new RelayCommand(async arg =>
    {
        try
        {
            var provider = GetStorageProvider();
            if (provider is null || !provider.CanPickFolder) return;
            var folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = L("Settings.Paths.ChooseProjectsRoot", "Choose projects root"),
                AllowMultiple = arg is not LocationRow
            });
            foreach (var folder in folders)
            {
                if (folder.TryGetLocalPath() is not { } path) continue;
                if (arg is LocationRow row) { row.Path = path; break; }
                if (!EditingLocations)
                {
                    Locations.Clear();
                    if (!string.IsNullOrWhiteSpace(ProjectsRootPath))
                        Locations.Add(new(new ProjectRootConfig { Id = "legacy", Name = new DirectoryInfo(ProjectsRootPath).Name,
                            Path = ProjectsRootPath, IsDefault = true }));
                    EditingLocations = true;
                }
                Locations.Add(new(new ProjectRootConfig { Name = folder.Name, Path = path, IsDefault = Locations.Count == 0 }));
            }
        }
        catch (Exception ex) { LocationError(ex); }
    });

    public ICommand RemoveLocation => new RelayCommand(arg => { if (arg is LocationRow row) Locations.Remove(row); });
    public ICommand MoveLocationUp => new RelayCommand(arg =>
    {
        if (arg is LocationRow row && Locations.IndexOf(row) is var i && i > 0) Locations.Move(i, i - 1);
    });
    public ICommand ChooseDefaultLocation => new RelayCommand(arg =>
    {
        if (arg is not LocationRow selected) return;
        bool enable = !selected.IsDefault;
        foreach (var row in Locations) row.IsDefault = row == selected && enable;
    });

    public ICommand CheckLocations => new RelayCommand(async _ =>
    {
        try
        {
            var draft = new AppConfig { ProjectRoots = Locations.Select((row, i) => row.ToConfig(i)).ToList() };
            var scan = await new ProjectDiscoveryService().ScanAsync(draft);
            foreach (var row in Locations)
            {
                var result = scan.Roots.FirstOrDefault(r => r.RootId == row.Id);
                if (!draft.ProjectRoots.Any(r => r.Id == row.Id && r.Path == row.Path && r.Enabled == row.Enabled)) continue;
                row.Status = result is null ? "" : result.State == RootScanState.Available
                    ? $"✓ {scan.Projects.Count(p => p.RootId == row.Id)}"
                    : L("Destinations.Test.Unavailable", "Unavailable");
            }
        }
        catch (Exception ex) { LocationError(ex); }
    });

    public ICommand SaveLocations => new RelayCommand(async _ =>
    {
        try
        {
            var edits = Locations.Select((row, i) => row.ToConfig(i)).ToArray();
            long revision = _locationsRevision;
            await Task.Run(() => _configStore.UpdateProjectRootsAsync(edits, revision));
            var config = await Task.Run(_configStore.Load);
            LoadLocations(config);
            ProjectsRootPath = config.ProjectsRoot ?? "";
            LocationMessage = string.Format(L("Settings.Status.Saved", "Saved at {0}"), DateTime.Now.ToShortTimeString());
            CheckLocations.Execute(null);
        }
        catch (Exception ex) { LocationError(ex); }
    });

    public ICommand ResetLocations => new RelayCommand(_ =>
    {
        var config = _configStore.Load();
        LoadLocations(config);
        ProjectsRootPath = config.ProjectsRoot ?? "";
    });

    private void LocationError(Exception ex)
    {
        DiagnosticsLogger.Record($"Project locations: {ex.Message}");
        LocationMessage = L("Locations.Error", "Check the paths or reload the settings and try again.");
    }
}
