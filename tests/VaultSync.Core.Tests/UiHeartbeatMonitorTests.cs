using System;
using System.Diagnostics;
using VaultSync.UI.Infrastructure;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class UiHeartbeatMonitorTests
{
    [Fact]
    public void StallIsReportedOnceAndRecoveryKeepsTheFirstResumedHeartbeat()
    {
        var monitor = new UiHeartbeatMonitor(0);
        long second = Stopwatch.Frequency;
        Assert.Null(monitor.Poll(2 * second).Hang);
        Assert.Equal(TimeSpan.FromSeconds(3), monitor.Poll(3 * second).Hang);
        Assert.Null(monitor.Poll(4 * second).Hang);
        monitor.Beat(6 * second);
        monitor.Beat(7 * second);
        Assert.Equal(TimeSpan.FromSeconds(6), monitor.Poll(8 * second).Recovery);
        Assert.Null(monitor.Poll(8 * second).Recovery);
    }

    [Fact]
    public void ANewStallDoesNotOverwritePendingRecovery()
    {
        var monitor = new UiHeartbeatMonitor(0);
        long second = Stopwatch.Frequency;
        Assert.NotNull(monitor.Poll(3 * second).Hang);
        monitor.Beat(4 * second);
        var observation = monitor.Poll(7 * second);
        Assert.Equal(TimeSpan.FromSeconds(4), observation.Recovery);
        Assert.Equal(TimeSpan.FromSeconds(3), observation.Hang);
    }
}
