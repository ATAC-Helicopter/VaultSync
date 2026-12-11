using Avalonia.Controls;
using Avalonia.Input;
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
