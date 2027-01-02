using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VaultSync.Core.Config;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Services;
using VaultSync.UI.ViewModels;
using VaultSync.UI.Views;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection(nameof(AvaloniaHeadlessCollection))]
public sealed class GuideResponsiveLayoutTests
{
    [Fact]
    public async Task Refresh_UpdatesProgressWithoutReplacingTheFiveGuideCards()
    {
        using var config = new TestAppConfigScope();
        using var session = HeadlessUnitTestSession.StartNew(typeof(GuideTestApp));
        await session.Dispatch(async () =>
        {
            // Shell navigation is unused here. Avoid starting the app's backup and metadata jobs.
            var shell = (AppViewModel)RuntimeHelpers.GetUninitializedObject(typeof(AppViewModel));
            var store = StaticAppConfigStore.Instance;
            var guide = new GuideViewModel(shell, store, new SqliteRepositoryFactory(store));
            var originalTopics = guide.Topics.ToArray();
            var originalTerms = guide.Terms.ToArray();
            string initialProgress = guide.ProgressSummary;

            await Task.WhenAll(Task.Run(guide.RefreshAsync), Task.Run(guide.RefreshAsync));

            Assert.NotEqual(initialProgress, guide.ProgressSummary);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, guide.Topics.Select(topic => topic.Number));
            Assert.Equal(originalTopics, guide.Topics, ReferenceEqualityComparer.Instance);
            Assert.Equal(originalTerms, guide.Terms, ReferenceEqualityComparer.Instance);
            return 0;
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(1200, false, 2, 3)]
    [InlineData(900, false, 2, 2)]
    [InlineData(719, true, 1, 2)]
    [InlineData(619, true, 1, 1)]
    public void ResponsiveLayout_UsesReadableColumns(
        double width,
        bool stackHeader,
        int topicColumns,
        int termColumns)
    {
        GuideView.ResponsiveLayout layout = GuideView.GetResponsiveLayout(width);

        Assert.Equal(stackHeader, layout.StackHeader);
        Assert.Equal(topicColumns, layout.TopicColumns);
        Assert.Equal(termColumns, layout.TermColumns);
    }

    [Theory]
    [InlineData(600)]
    [InlineData(900)]
    [InlineData(1200)]
    public async Task RenderedGuideCardsRemainUniqueAcrossRefreshLocalizationAndNavigation(double width)
    {
        using var config = new TestAppConfigScope();
        using var session = HeadlessUnitTestSession.StartNew(typeof(GuideTestApp));
        await session.Dispatch(async () =>
        {
            var previous = LocalizationProvider.Service;
            var localization = new LocalizationService();
            LocalizationProvider.Initialize(localization);
            var shell = (AppViewModel)RuntimeHelpers.GetUninitializedObject(typeof(AppViewModel));
            var store = StaticAppConfigStore.Instance;
            var guide = new GuideViewModel(shell, store, new SqliteRepositoryFactory(store));
            var view = new GuideView { DataContext = guide };
            var window = new Window { Width = width, Height = 720, Content = view };
            try
            {
                window.Show();
                await AssertRenderedGuide(view, guide);

                // Exercise the same cached view model through overlapping progress
                // refreshes and real translated content, not just collection counts.
                foreach (string language in new[] { "it", "ar", "en" })
                {
                    Task refresh = Task.WhenAll(Task.Run(guide.RefreshAsync), Task.Run(guide.RefreshAsync));
                    Assert.True(localization.SetLanguage(language));
                    guide.ReapplyLocalization();
                    await refresh;
                    await AssertRenderedGuide(view, guide);

                    // Reattach the same cached guide, then recreate its view.
                    window.Content = null;
                    await FlushLayout();
                    window.Content = view;
                    await AssertRenderedGuide(view, guide);
                    view = new GuideView { DataContext = guide };
                    window.Content = view;
                    await AssertRenderedGuide(view, guide);
                }
            }
            finally
            {
                window.Close();
                LocalizationProvider.Initialize(previous!);
            }
            return 0;
        }, CancellationToken.None);
    }

    private static Task FlushLayout() =>
        Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background).GetTask();

    private static async Task AssertRenderedGuide(GuideView view, GuideViewModel guide)
    {
        await FlushLayout();
        var topics = view.FindControl<ItemsControl>("GuideTopicsItems")!;
        var terms = view.FindControl<ItemsControl>("GuideTermsItems")!;
        Assert.NotNull(topics.ItemsPanelRoot);
        Assert.NotNull(terms.ItemsPanelRoot);
        Assert.Equal(5, topics.ItemsPanelRoot!.Children.Count);
        Assert.Equal(7, terms.ItemsPanelRoot!.Children.Count);

        // Check realized visual labels and actions, independently of ItemsSource.
        var topicTexts = topics.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
        Assert.Equal(new[] { "1", "2", "3", "4", "5" },
            topicTexts.Where(text => text is "1" or "2" or "3" or "4" or "5"));
        foreach (var topic in guide.Topics)
            Assert.Single(topicTexts, text => text == topic.Title);
        var actions = topics.GetVisualDescendants().OfType<Button>().ToArray();
        Assert.Equal(5, actions.Length);
        foreach (var topic in guide.Topics)
            Assert.Single(actions, button => ReferenceEquals(button.Command, topic.ActionCommand)
                && Equals(button.Content, topic.ActionLabel));
        var termTexts = terms.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
        foreach (var term in guide.Terms)
            Assert.Single(termTexts, text => text == term.Title);
    }

    public sealed class GuideTestApp : Application
    {
        public override void Initialize() => Styles.Add(new FluentTheme());

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<GuideTestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
