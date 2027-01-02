using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI;
using VaultSync.UI.Views;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection(nameof(AvaloniaHeadlessCollection))]
public sealed class DestinationPulseLifecycleTests
{
    [Fact]
    public async Task DestinationPulseStyleStopsWhenHiddenAndStaysOffInLinuxPerformanceMode()
    {
        using var config = new TestAppConfigScope();
        using var session = HeadlessUnitTestSession.StartNew(typeof(App));
        await session.Dispatch(() =>
        {
            var pulse = new Border { IsVisible = false };
            pulse.Classes.Add("pulse-ring");
            var window = new DestinationPulseTestWindow { Content = new BackupsView { Content = pulse } };
            try
            {
                window.Show();
                Assert.True(double.IsNaN(pulse.Width));

                pulse.IsVisible = true;
                Assert.False(double.IsNaN(pulse.Width));

                window.Hide();
                Assert.True(double.IsNaN(pulse.Width));

                window.Show();
                Assert.False(double.IsNaN(pulse.Width));

                window.WindowState = WindowState.Minimized;
                Assert.True(double.IsNaN(pulse.Width));

                window.WindowState = WindowState.Normal;
                Assert.False(double.IsNaN(pulse.Width));

                window.Classes.Add("linux-performance");
                Assert.True(double.IsNaN(pulse.Width));
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, CancellationToken.None);
    }

    private sealed class DestinationPulseTestWindow : Window { }
}
