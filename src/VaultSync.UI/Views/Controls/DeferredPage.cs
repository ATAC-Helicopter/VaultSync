using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace VaultSync.UI.Views.Controls;

public sealed class DeferredPage : Panel
{
    public IDataTemplate? PageTemplate { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Keep the first view so returning to a page preserves its UI state.
        if (Children.Count == 0 && PageTemplate?.Build(DataContext) is { } page)
            Children.Add(page);

        return base.MeasureOverride(availableSize);
    }
}
