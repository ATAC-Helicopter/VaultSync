using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using VaultSync.UI.Views.Controls;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection(nameof(AvaloniaHeadlessCollection))]
public sealed class DeferredPageTests
{
    [Fact]
    public async Task HiddenPageBuildsOnFirstLayoutAndKeepsItsEditorState()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(GuideResponsiveLayoutTests.GuideTestApp));
        await session.Dispatch(() =>
        {
            int builds = 0;
            var page = new DeferredPage
            {
                IsVisible = false,
                PageTemplate = new FuncDataTemplate<object>((_, _) =>
                {
                    builds++;
                    return new TextBox();
                })
            };
            var window = new Window { Width = 480, Height = 360, Content = page };

            try
            {
                window.Show();
                window.UpdateLayout();
                Assert.Empty(page.Children);
                Assert.Equal(0, builds);

                page.IsVisible = true;
                window.UpdateLayout();
                var editor = Assert.IsType<TextBox>(Assert.Single(page.Children));
                editor.Text = "Unsaved change";

                page.IsVisible = false;
                window.UpdateLayout();
                window.Hide();
                window.Show();
                page.IsVisible = true;
                window.UpdateLayout();

                Assert.Same(editor, Assert.Single(page.Children));
                Assert.Equal("Unsaved change", editor.Text);
                Assert.Equal(1, builds);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, CancellationToken.None);
    }
}
