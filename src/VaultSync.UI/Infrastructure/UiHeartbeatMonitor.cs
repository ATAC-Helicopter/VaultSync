using System;
using System.Diagnostics;
using System.Threading;

namespace VaultSync.UI.Infrastructure;

internal sealed class UiHeartbeatMonitor(long startedAt)
{
    private static readonly TimeSpan HangThreshold = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SampleInterval = TimeSpan.FromMinutes(15);
    private readonly Lock _gate = new();
    private long _lastBeat = startedAt;
    private long _lastSample = startedAt;
    private bool _hangReported;
    private TimeSpan? _recovery;
    private TimeSpan _lastInterval;

    internal void Beat(long? timestamp = null)
    {
        lock (_gate)
        {
            long now = timestamp ?? Stopwatch.GetTimestamp();
            _lastInterval = Stopwatch.GetElapsedTime(_lastBeat, now);
            _lastBeat = now;
            if (_hangReported)
                _recovery = _lastInterval;
            _hangReported = false;
        }
    }

    internal (TimeSpan? Recovery, TimeSpan? Sample, TimeSpan? Hang) Poll(long now)
    {
        lock (_gate)
        {
            TimeSpan? recovery = _recovery;
            _recovery = null;
            TimeSpan age = Stopwatch.GetElapsedTime(_lastBeat, now);
            TimeSpan? hang = null;
            if (!_hangReported && age >= HangThreshold)
            {
                _hangReported = true;
                hang = age;
            }

            TimeSpan? sample = null;
            if (age < HangThreshold && Stopwatch.GetElapsedTime(_lastSample, now) >= SampleInterval)
            {
                _lastSample = now;
                sample = recovery is null ? _lastInterval : null;
            }

            return (recovery, sample, hang);
        }
    }
}
