// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.ActivityDetector;
using Kexi.Core.Intelligence;
using Kexi.Core.Interfaces;
using Kexi.Core.Keyboard;
using Kexi.Core.Models;

namespace Kexi.Core.Controller;

/// <summary>
/// Central headless coordinator owning the 5 decoupled modules.
/// Runs completely independently of the Main Dashboard window so closing/hiding
/// the dashboard never disables Adaptive Mode, keyboard hooks, Mini Toggle, or System Tray.
/// </summary>
public sealed class AdaptiveSystemController : IDisposable
{
    private readonly IConfigService _configService;
    private readonly ActivityDetectorService _detector;
    private readonly AdaptiveIntelligenceEngine _intelligence;
    private readonly KeyboardManager _keyboardManager;
    private readonly ISystemActionExecutor _actionExecutor;
    private readonly object _gate = new();

    private bool _adaptiveEnabled;
    private bool _emergencyBypass;
    private bool _hudUserEnabled;
    private bool _miniToggleVisible;
    private ActivityType? _manualOverride;
    private ActivityType _detectedActivity = ActivityType.Default;
    private ProfileDefinition _activeProfile;
    private ActivitySignal _currentSignal = ActivitySignal.Empty;
    private string _matchedRuleReason = "Initializing...";
    private double _confidence = 1.0;
    private string? _lastActionFeedback;
    private bool _started;

    public AdaptiveSystemController(
        IConfigService configService,
        IWindowContextProvider contextProvider,
        IKeyboardHookAdapter hookAdapter,
        ISystemActionExecutor actionExecutor,
        IContextClassifier? classifier = null)
    {
        _configService = configService;
        _actionExecutor = actionExecutor;
        _intelligence = new AdaptiveIntelligenceEngine(classifier);

        var config = _configService.CurrentConfig;
        _adaptiveEnabled = config.Settings.AdaptiveEnabledOnStart;
        _hudUserEnabled = config.Settings.ShowTaskbarHudWhenAdaptive;
        _miniToggleVisible = config.Settings.ShowMiniToggleOnStart;
        _activeProfile = AdaptiveIntelligenceEngine.ResolveProfileByActivity(config, ActivityType.Default);

        _detector = new ActivityDetectorService(
            contextProvider,
            config.Settings.PollIntervalMs,
            config.Settings.DebounceMs);

        _keyboardManager = new KeyboardManager(
            hookAdapter,
            actionExecutor,
            _activeProfile,
            config.Settings);

        _detector.SignalChanged += OnSignalChanged;
        _configService.ConfigReloaded += OnConfigReloaded;
        _configService.ConfigError += OnConfigError;
        _keyboardManager.EmergencyBypassToggled += (_, _) => ToggleEmergencyBypass();
        _keyboardManager.AdaptiveToggleRequested += (_, _) => ToggleAdaptiveMode();
        _keyboardManager.DashboardRequested += (_, _) => DashboardRequested?.Invoke(this, EventArgs.Empty);
        _keyboardManager.ActionFeedback += (_, msg) => SetFeedback(msg);
    }

    public AppConfig Config => _configService.CurrentConfig;
    public AdaptiveIntelligenceEngine Intelligence => _intelligence;

    public event EventHandler<RuntimeState>? StateChanged;
    public event EventHandler? DashboardRequested;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        var config = _configService.CurrentConfig;
        _adaptiveEnabled = config.Settings.AdaptiveEnabledOnStart;
        _hudUserEnabled = config.Settings.ShowTaskbarHudWhenAdaptive;
        _miniToggleVisible = config.Settings.ShowMiniToggleOnStart;
        _detector.UpdateTimings(config.Settings.PollIntervalMs, config.Settings.DebounceMs);

        EvaluateAndApply(_detector.CurrentSignal);
        _detector.Start();
        _configService.StartWatching();
        EmitState();
    }

    public RuntimeState GetSnapshot()
    {
        lock (_gate)
        {
            return new RuntimeState(
                AdaptiveEnabled: _adaptiveEnabled,
                EmergencyBypassActive: _emergencyBypass,
                IsHookInstalled: _keyboardManager.IsHookInstalled,
                IsHudVisible: _adaptiveEnabled && _hudUserEnabled,
                IsMiniToggleVisible: _miniToggleVisible,
                DetectedActivity: _detectedActivity,
                ManualOverride: _manualOverride,
                ActiveProfile: _activeProfile,
                CurrentSignal: _currentSignal,
                MatchedRuleReason: _matchedRuleReason,
                Confidence: _confidence,
                CurrentVolumePercent: SafeGet(() => _actionExecutor.GetVolumePercent(), 50),
                IsMuted: SafeGet(() => _actionExecutor.IsMuted(), false),
                CurrentBrightnessPercent: SafeGet(() => _actionExecutor.GetBrightnessPercent(), 75),
                IsBrightnessSupported: _actionExecutor.IsBrightnessSupported,
                LastActionFeedback: _lastActionFeedback,
                ConfigPath: _configService.ConfigPath,
                LastConfigError: _configService.LastError);
        }
    }

    public void SetAdaptiveMode(bool enabled)
    {
        lock (_gate)
        {
            _adaptiveEnabled = enabled;
            if (!enabled)
            {
                _emergencyBypass = false;
            }
            _lastActionFeedback = enabled ? "Adaptive Mode ON" : "Adaptive Mode OFF (pass-through)";
        }

        SyncKeyboardManager();
        EmitState();
    }

    public void ToggleAdaptiveMode()
    {
        bool next;
        lock (_gate)
        {
            next = !_adaptiveEnabled;
        }
        SetAdaptiveMode(next);
    }

    public void ToggleEmergencyBypass()
    {
        lock (_gate)
        {
            _emergencyBypass = !_emergencyBypass;
            _lastActionFeedback = _emergencyBypass
                ? "Emergency Bypass ACTIVE (keys pass through)"
                : "Emergency Bypass cleared";
        }

        SyncKeyboardManager();
        EmitState();
    }

    public void SetManualOverride(ActivityType? activity)
    {
        lock (_gate)
        {
            _manualOverride = activity;
            _lastActionFeedback = activity.HasValue
                ? $"Forced mode: {activity.Value}"
                : "Auto detection resumed";
        }

        EvaluateAndApply(_detector.CurrentSignal);
        EmitState();
    }

    public void SetHudEnabled(bool enabled)
    {
        lock (_gate)
        {
            _hudUserEnabled = enabled;
        }
        EmitState();
    }

    public void SetMiniToggleVisible(bool visible)
    {
        lock (_gate)
        {
            _miniToggleVisible = visible;
        }
        EmitState();
    }

    public void ExecuteAction(ActionType action, string? value = null)
    {
        switch (action)
        {
            case ActionType.ToggleAdaptive:
                ToggleAdaptiveMode();
                return;
            case ActionType.ToggleEmergencyBypass:
                ToggleEmergencyBypass();
                return;
            case ActionType.ShowDashboard:
                DashboardRequested?.Invoke(this, EventArgs.Empty);
                return;
        }

        var feedback = _actionExecutor.Execute(action, value, _configService.CurrentConfig.Settings);
        SetFeedback(feedback);
    }

    public void ReloadConfig()
    {
        try
        {
            var cfg = _configService.Load();
            ApplyNewConfig(cfg);
            SetFeedback("Config reloaded successfully");
        }
        catch (Exception ex)
        {
            SetFeedback($"Config reload failed: {ex.Message}");
        }
    }

    public void RequestDashboard() => DashboardRequested?.Invoke(this, EventArgs.Empty);

    private void OnSignalChanged(object? sender, ActivitySignal signal)
    {
        EvaluateAndApply(signal);
        EmitState();
    }

    private void OnConfigReloaded(object? sender, AppConfig config)
    {
        ApplyNewConfig(config);
        SetFeedback("Config hot-reloaded");
    }

    private void OnConfigError(object? sender, string error)
    {
        EmitState();
    }

    private void ApplyNewConfig(AppConfig config)
    {
        _detector.UpdateTimings(config.Settings.PollIntervalMs, config.Settings.DebounceMs);
        EvaluateAndApply(_detector.CurrentSignal);
        EmitState();
    }

    private void EvaluateAndApply(ActivitySignal signal)
    {
        ActivityType? manualOverride;
        lock (_gate)
        {
            _currentSignal = signal;
            manualOverride = _manualOverride;
        }

        var (activityEvent, profile) = _intelligence.Evaluate(signal, _configService.CurrentConfig, manualOverride);

        lock (_gate)
        {
            _detectedActivity = manualOverride.HasValue ? _detectedActivity : activityEvent.Activity;
            _activeProfile = profile;
            _matchedRuleReason = activityEvent.MatchedRule;
            _confidence = activityEvent.Confidence;
        }

        SyncKeyboardManager();
    }

    private void SyncKeyboardManager()
    {
        bool adaptive;
        bool bypass;
        ProfileDefinition profile;
        lock (_gate)
        {
            adaptive = _adaptiveEnabled;
            bypass = _emergencyBypass;
            profile = _activeProfile;
        }

        _keyboardManager.UpdateState(adaptive, bypass, profile, _configService.CurrentConfig.Settings);
    }

    private void SetFeedback(string message)
    {
        lock (_gate)
        {
            _lastActionFeedback = message;
        }
        EmitState();
    }

    private void EmitState()
    {
        StateChanged?.Invoke(this, GetSnapshot());
    }

    private static T SafeGet<T>(Func<T> getter, T fallback)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }

    public void Dispose()
    {
        _detector.SignalChanged -= OnSignalChanged;
        _configService.ConfigReloaded -= OnConfigReloaded;
        _configService.ConfigError -= OnConfigError;
        _detector.Dispose();
        _keyboardManager.Dispose();
        _configService.Dispose();
    }
}
