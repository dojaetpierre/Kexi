// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.Models;

namespace Kexi.Core.Interfaces;

/// <summary>
/// OS-agnostic provider that inspects the active foreground window/process.
/// </summary>
public interface IWindowContextProvider
{
    ActivitySignal CaptureCurrentSignal();
}

/// <summary>
/// Extensible intelligence interface mapping an <see cref="ActivitySignal"/> to a target mode/profile.
/// Start with <see cref="Intelligence.RuleBasedContextClassifier"/>; AI/ML classifiers can implement this
/// interface and be plugged into <see cref="Intelligence.AdaptiveIntelligenceEngine"/> without modifying UI or hooks.
/// </summary>
public interface IContextClassifier
{
    string Name { get; }

    ClassificationResult Classify(ActivitySignal signal, AppConfig config);
}

/// <summary>
/// OS-agnostic keyboard interception hook adapter.
/// </summary>
public interface IKeyboardHookAdapter : IDisposable
{
    bool IsInstalled { get; }

    /// <summary>
    /// Raised on every intercepted key event. Return true to suppress the original key.
    /// </summary>
    event Func<HookKeyEvent, bool>? KeyIntercepted;

    bool Install();

    void Uninstall();
}

/// <summary>
/// OS-agnostic executor for system/media/dev actions triggered by key mappings or HUD buttons.
/// </summary>
public interface ISystemActionExecutor
{
    int GetVolumePercent();
    bool IsMuted();
    int AdjustVolume(int deltaPercent);
    bool ToggleMute();

    void MediaPlayPause();
    void MediaNext();
    void MediaPrevious();

    bool IsBrightnessSupported { get; }
    int GetBrightnessPercent();
    int AdjustBrightness(int deltaPercent);

    bool SendShortcut(string shortcut);
    bool LaunchProcess(string commandOrPath);
    bool CopyText(string text);

    /// <summary>
    /// Dispatches a high-level <see cref="ActionType"/> and returns human-readable status feedback.
    /// </summary>
    string Execute(ActionType action, string? value, GlobalSettings settings);
}

/// <summary>
/// Configuration loader, validator, saver, and hot-reload watcher.
/// </summary>
public interface IConfigService : IDisposable
{
    string ConfigPath { get; }
    AppConfig CurrentConfig { get; }
    string? LastError { get; }

    event EventHandler<AppConfig>? ConfigReloaded;
    event EventHandler<string>? ConfigError;

    AppConfig Load();
    IReadOnlyList<string> Validate(AppConfig config);
    void Save(AppConfig config);
    void StartWatching();
    void StopWatching();
}
