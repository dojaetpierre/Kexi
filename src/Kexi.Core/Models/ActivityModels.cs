// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

namespace Kexi.Core.Models;

/// <summary>
/// Snapshot of the currently active foreground application context on the OS.
/// </summary>
public sealed record ActivitySignal(
    string ProcessName,
    string WindowTitle,
    string ExecutablePath,
    bool IsFullscreen,
    DateTimeOffset Timestamp)
{
    public static ActivitySignal Empty { get; } = new(
        string.Empty,
        string.Empty,
        string.Empty,
        false,
        DateTimeOffset.UtcNow);
}

/// <summary>
/// Debounced activity event emitted by the Activity Detector and classified by the Intelligence Engine.
/// </summary>
public sealed record ActivityEvent(
    ActivityType Activity,
    ActivitySignal Signal,
    string MatchedRule,
    double Confidence,
    DateTimeOffset EmittedAt);

/// <summary>
/// Classification result returned by any <see cref="Interfaces.IContextClassifier"/> implementation.
/// </summary>
public sealed record ClassificationResult(
    ActivityType Activity,
    string ProfileId,
    string Reason,
    double Confidence);
