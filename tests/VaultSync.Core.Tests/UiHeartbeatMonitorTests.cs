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

    [Fact]
    public void BackgroundBeatsMaintainWatchdogWithoutInflatingForegroundSamples()
    {
        var monitor = new UiHeartbeatMonitor(0);
        long second = Stopwatch.Frequency;
        long sampleDue = 15 * 60 * second;

        monitor.Beat(sampleDue, includeInLatencySamples: false);
        Assert.Null(monitor.Poll(sampleDue + second).Hang);
        Assert.Null(monitor.Poll(sampleDue + second).Sample);

        monitor.Beat(sampleDue + second);
        Assert.Null(monitor.Poll(sampleDue + second).Sample);
        monitor.Beat(sampleDue + second + second / 4);
        Assert.Equal(TimeSpan.FromMilliseconds(250), monitor.Poll(sampleDue + second + second / 4).Sample);

        monitor.Beat(sampleDue + 2 * second, includeInLatencySamples: false);
        Assert.NotNull(monitor.Poll(sampleDue + 5 * second).Hang);
        monitor.Beat(sampleDue + 6 * second, includeInLatencySamples: false);
        Assert.Equal(TimeSpan.FromSeconds(4), monitor.Poll(sampleDue + 6 * second).Recovery);
    }
}
