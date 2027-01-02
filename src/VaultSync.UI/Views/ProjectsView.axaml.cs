using VaultSync.UI.Services;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia;
using VaultSync.UI.Infrastructure;
using VaultSync.UI.ViewModels;

namespace VaultSync.UI.Views
{
    public partial class ProjectsView : UserControl
    {
        public ProjectsView()
        {
            InitializeComponent();
            AttachedToVisualTree += OnAttachedToVisualTree;
        }

        private async void OnRelocate(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not ProjectsViewModel vm || vm.SelectedProject is not { IsRegistered: true } item ||
                TopLevel.GetTopLevel(this) is not Window parent || !parent.StorageProvider.CanPickFolder) return;
            var title = LocalizationProvider.Service?.GetString("Locations.Relocate") ?? item.Name;
            var folders = await parent.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
            if (folders.Count != 1 || folders[0].TryGetLocalPath() is not { } target) return;
            var save = new Button { Content = LocalizationProvider.Service?.GetString("Common.Save") };
            var cancel = new Button { Content = LocalizationProvider.Service?.GetString("Common.Cancel") };
            var dialog = new Window
            {
                Title = title, Width = 480, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new StackPanel
                {
                    Margin = new Thickness(20), Spacing = 12, Children =
                    {
                        new TextBlock { Text = item.Name, FontWeight = Avalonia.Media.FontWeight.Bold },
                        new TextBlock { Text = item.Path, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                        new TextBlock { Text = target, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                        new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { cancel, save } }
                    }
                }
            };
            save.Click += (_, _) => dialog.Close(true);
            cancel.Click += (_, _) => dialog.Close(false);
            if (await dialog.ShowDialog<bool>(parent)) await vm.RelocateAsync(item, target);
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (DataContext is ProjectsViewModel vm)
                vm.EnsureLoaded();
        }

        // Grouped and ungrouped lists share one selection. A list that does not
        // contain the newly selected item may clear its own selection; that
        // must not clear the project selected in a different list.
        private void OnProjectSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (sender is ListBox list &&
                ReferenceEquals(e.Source, list) &&
                DataContext is ProjectsViewModel vm &&
                list.SelectedItem is ProjectItemViewModel project &&
                e.AddedItems.Contains(project) &&
                vm.Projects.Contains(project) &&
                !ReferenceEquals(vm.SelectedProject, project))
            {
                vm.SelectedProject = project;
            }
        }

        private void OnProjectTagPillDoubleTapped(object? sender, TappedEventArgs e)
        {
            if (DataContext is not ProjectsViewModel vm)
                return;

            if (sender is not Control control || control.DataContext is not ProjectTagChip chip)
                return;

            vm.BeginEditProjectTag(chip.Value);
            e.Handled = true;
        }

        private void OnProjectTagInputKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            if (DataContext is not ProjectsViewModel vm)
                return;

            if (!vm.CommitProjectTagInputCommand.CanExecute(null))
                return;

            vm.CommitProjectTagInputCommand.Execute(null);
            e.Handled = true;
        }
    }
}
