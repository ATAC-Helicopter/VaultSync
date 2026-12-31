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
    private TimeSpan? _sampleInterval;
    private bool _previousBeatCanSample = true;

    internal void Beat(long? timestamp = null, bool includeInLatencySamples = true)
    {
        lock (_gate)
        {
            long now = timestamp ?? Stopwatch.GetTimestamp();
            TimeSpan interval = Stopwatch.GetElapsedTime(_lastBeat, now);
            _sampleInterval = includeInLatencySamples && _previousBeatCanSample ? interval : null;
            _previousBeatCanSample = includeInLatencySamples;
            _lastBeat = now;
            if (_hangReported)
                _recovery = interval;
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
            if (_sampleInterval is { } interval && age < HangThreshold &&
                Stopwatch.GetElapsedTime(_lastSample, now) >= SampleInterval)
            {
                _lastSample = now;
                sample = recovery is null ? interval : null;
            }

            return (recovery, sample, hang);
        }
    }
}
