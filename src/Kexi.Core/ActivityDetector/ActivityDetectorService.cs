// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Core.ActivityDetector;

/// <summary>
/// Monitors the foreground application context via <see cref="IWindowContextProvider"/> and emits
/// debounced activity signals so brief window flickers (e.g. Alt+Tab) do not cause profile thrashing.
/// </summary>
public sealed class ActivityDetectorService : IDisposable
{
    private readonly IWindowContextProvider _contextProvider;
    private readonly object _gate = new();

    private CancellationTokenSource? _cts;
    private Task? _pollTask;

    private ActivitySignal _stableSignal = ActivitySignal.Empty;
    private ActivitySignal? _pendingSignal;
    private DateTimeOffset _pendingSince;
    private int _pollIntervalMs;
    private int _debounceMs;

    public ActivityDetectorService(
        IWindowContextProvider contextProvider,
        int pollIntervalMs = 350,
        int debounceMs = 600)
    {
        _contextProvider = contextProvider;
        _pollIntervalMs = Math.Max(100, pollIntervalMs);
        _debounceMs = Math.Max(0, debounceMs);
    }

    public ActivitySignal CurrentSignal
    {
        get
        {
            lock (_gate)
            {
                return _stableSignal;
            }
        }
    }

    public event EventHandler<ActivitySignal>? SignalChanged;

    public void UpdateTimings(int pollIntervalMs, int debounceMs)
    {
        lock (_gate)
        {
            _pollIntervalMs = Math.Max(100, pollIntervalMs);
            _debounceMs = Math.Max(0, debounceMs);
        }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_cts is not null)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _pollTask = Task.Run(() => PollLoopAsync(token), token);
        }
    }

    public void Stop()
    {
        CancellationTokenSource? cts;
        Task? task;

        lock (_gate)
        {
            cts = _cts;
            task = _pollTask;
            _cts = null;
            _pollTask = null;
        }

        if (cts is not null)
        {
            cts.Cancel();
            try
            {
                task?.Wait(TimeSpan.FromSeconds(1));
            }
            catch (AggregateException)
            {
                // Expected on cancellation.
            }
            cts.Dispose();
        }
    }

    /// <summary>
    /// Feeds a single signal snapshot through the debounce filter. Exposed publicly for deterministic unit testing.
    /// Returns true if the debounced stable signal changed and <see cref="SignalChanged"/> was raised.
    /// </summary>
    public bool ProcessSignal(ActivitySignal candidate)
    {
        bool shouldEmit = false;

        lock (_gate)
        {
            // Ignore empty/transient handles when we already have a real foreground app.
            if (string.IsNullOrWhiteSpace(candidate.ProcessName) && !string.IsNullOrWhiteSpace(_stableSignal.ProcessName))
            {
                return false;
            }

            if (IsSameContext(_stableSignal, candidate))
            {
                // Stable context confirmed; reset any pending flicker candidate.
                _pendingSignal = null;
                return false;
            }

            if (_debounceMs == 0)
            {
                _stableSignal = candidate;
                _pendingSignal = null;
                shouldEmit = true;
            }
            else if (_pendingSignal is null || !IsSameContext(_pendingSignal, candidate))
            {
                // New candidate context observed; begin debounce window.
                _pendingSignal = candidate;
                _pendingSince = candidate.Timestamp;
            }
            else if ((candidate.Timestamp - _pendingSince).TotalMilliseconds >= _debounceMs)
            {
                // Candidate remained active past debounce threshold; commit it.
                _stableSignal = candidate;
                _pendingSignal = null;
                shouldEmit = true;
            }
        }

        if (shouldEmit)
        {
            SignalChanged?.Invoke(this, candidate);
        }

        return shouldEmit;
    }

    /// <summary>
    /// Performs one immediate sample from <see cref="IWindowContextProvider"/> and runs debounce evaluation.
    /// </summary>
    public bool PollOnce()
    {
        var signal = _contextProvider.CaptureCurrentSignal();
        return ProcessSignal(signal);
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                PollOnce();
            }
            catch
            {
                // Never crash the detector loop on a transient OS handle error.
            }

            int delay;
            lock (_gate)
            {
                delay = _pollIntervalMs;
            }

            try
            {
                await Task.Delay(delay, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static bool IsSameContext(ActivitySignal a, ActivitySignal b)
    {
        return string.Equals(a.ProcessName, b.ProcessName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.WindowTitle, b.WindowTitle, StringComparison.Ordinal)
            && a.IsFullscreen == b.IsFullscreen;
    }

    public void Dispose()
    {
        Stop();
    }
}
