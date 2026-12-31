#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Infrastructure;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection("Product diagnostic lifecycle")]
public sealed class ActiveInstallationReporterTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task StartupNoticeDefaultsToKeepEnabledAndOffersOptOut(bool? selection)
    {
        using var directory = new TempDirectory();
        using var diagnostics = new ProductDiagnosticReporter(Path.Combine(directory.Path, "diagnostics"));
        Assert.True(diagnostics.SetConsent(false));
        ProductDiagnostics.InitializeForTests(diagnostics);
        using var activity = new ActiveInstallationReporter(Path.Combine(directory.Path, "activity"),
            new HttpClient(new Transport()), new Clock());
        using var session = HeadlessUnitTestSession.StartNew(typeof(ActivityTestApp));
        try
        {
            await session.Dispatch(async () =>
            {
                var owner = new Window();
                owner.Show();
                try
                {
                    Task startup = ProductDiagnosticWindows.ShowStartupNoticesAsync(owner, activity);
                    Window notice = Assert.Single(owner.OwnedWindows);
                    Button[] buttons = notice.GetLogicalDescendants().OfType<Button>().ToArray();
                    Button keepEnabled = Assert.Single(buttons, button => button.IsDefault);
                    Button disable = Assert.Single(buttons, button => Equals(button.Content, "Activity.Disable"));
                    Assert.False(activity.Enabled);
                    if (selection is null)
                        notice.Close();
                    else
                        (selection.Value ? keepEnabled : disable).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await startup;
                    Assert.Equal(selection == true, activity.Enabled);
                    Assert.Equal(selection is null, activity.NeedsNotice);
                }
                finally { owner.Close(); }
                return 0;
            }, CancellationToken.None);
        }
        finally { ProductDiagnostics.Shutdown(); }
    }

    [Fact]
    public async Task DayTokenSurvivesRestartAndSameDayOptOutButChangesAfterNewActivity()
    {
        using var directory = new TempDirectory();
        var clock = new Clock();
        var transport = new Transport();
        using (var reporter = new ActiveInstallationReporter(directory.Path, new HttpClient(transport, false), clock))
        {
            Assert.True(reporter.NeedsNotice);
            reporter.MarkActive();
            await reporter.FlushAsync();
            Assert.Empty(transport.Packets);
            Assert.Empty(Directory.EnumerateFiles(directory.Path));
            Assert.True(reporter.SetConsent(true));
            Assert.False(reporter.NeedsNotice);
            await reporter.FlushAsync();
            reporter.MarkActive();
            await reporter.FlushAsync();
            Assert.Single(transport.Packets);
            Assert.True(reporter.SetConsent(false));
        }

        using var restarted = new ActiveInstallationReporter(directory.Path, new HttpClient(transport), clock);
        Assert.False(restarted.Enabled);
        Assert.False(restarted.NeedsNotice);
        restarted.MarkActive();
        await restarted.FlushAsync();
        Assert.Single(transport.Packets);
        Assert.True(restarted.SetConsent(true));
        await restarted.FlushAsync();
        Assert.Equal(transport.Packets[0], transport.Packets[1]);

        clock.Now = clock.Now.AddDays(1);
        await restarted.FlushAsync();
        Assert.Equal(2, transport.Packets.Count);
        Assert.False(File.Exists(Path.Combine(directory.Path, "daily-token")));
        restarted.MarkActive();
        await restarted.FlushAsync();
        Assert.Equal(3, transport.Packets.Count);
        Assert.StartsWith("2026-11-29 ", transport.Packets[2]);
        Assert.NotEqual(transport.Packets[0][11..], transport.Packets[2][11..]);
    }

    [Fact]
    public async Task FirstRunCanDeclineOrCloseBeforeAnyActivityIsSent()
    {
        using var directory = new TempDirectory();
        var transport = new Transport();
        var clock = new Clock();
        using (var unopened = new ActiveInstallationReporter(directory.Path, new HttpClient(transport, false), clock))
        {
            unopened.MarkActive();
            await unopened.FlushAsync();
            Assert.True(unopened.NeedsNotice);
        }
        using (var firstRun = new ActiveInstallationReporter(directory.Path, new HttpClient(transport, false), clock))
        {
            Assert.True(firstRun.NeedsNotice);
            Assert.True(firstRun.SetConsent(false));
            firstRun.MarkActive();
            await firstRun.FlushAsync();
            Assert.False(firstRun.NeedsNotice);
        }
        using var nextRun = new ActiveInstallationReporter(directory.Path, new HttpClient(transport), clock);
        Assert.False(nextRun.NeedsNotice);
        Assert.False(nextRun.Enabled);
        nextRun.MarkActive();
        await nextRun.FlushAsync();
        Assert.Empty(transport.Packets);
    }

    [Fact]
    public async Task RetryReusesTokenAndOptOutCancelsInflightDelivery()
    {
        using var directory = new TempDirectory();
        var clock = new Clock();
        var transport = new Transport { Status = HttpStatusCode.ServiceUnavailable };
        using var reporter = new ActiveInstallationReporter(directory.Path, new HttpClient(transport), clock);
        Assert.True(reporter.SetConsent(true));
        await reporter.FlushAsync();
        await reporter.FlushAsync();
        Assert.Single(transport.Packets);
        clock.Now = clock.Now.AddMinutes(1);

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.Wait = async cancellation =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);
        };
        Task inFlight = reporter.FlushAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(reporter.SetConsent(false));
        await inFlight.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, transport.Packets.Count);
        Assert.Equal(transport.Packets[0], transport.Packets[1]);
        clock.Now = clock.Now.AddMinutes(10);
        reporter.MarkActive();
        await reporter.FlushAsync();
        Assert.Equal(2, transport.Packets.Count);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            => new ManualTimer();

        private sealed class ManualTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    public sealed class ActivityTestApp : Application
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<ActivityTestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }

    private sealed class Transport : HttpMessageHandler
    {
        public List<string> Packets { get; } = [];
        public HttpStatusCode Status { get; init; } = HttpStatusCode.NoContent;
        public Func<CancellationToken, Task>? Wait { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("https://fglabs.dev/api/vaultsync/activity", request.RequestUri!.AbsoluteUri);
            Assert.Empty(request.Headers);
            Assert.Equal("text/plain", request.Content!.Headers.ContentType!.MediaType);
            string packet = await request.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(47, packet.Length);
            Assert.Equal(4, Guid.Parse(packet[11..]).Version);
            Packets.Add(packet);
            if (Wait is not null) await Wait(cancellationToken);
            return new HttpResponseMessage(Status);
        }
    }
}
