// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Core.Keyboard;

/// <summary>
/// Intercepts keyboard events from <see cref="IKeyboardHookAdapter"/> when Adaptive Mode is enabled,
/// guarantees safe pass-through of critical OS shortcuts, handles the global emergency bypass hotkey,
/// and dispatches active profile key mappings via <see cref="ISystemActionExecutor"/>.
/// </summary>
public sealed class KeyboardManager : IDisposable
{
    private readonly IKeyboardHookAdapter _hookAdapter;
    private readonly ISystemActionExecutor _actionExecutor;
    private readonly object _gate = new();

    private bool _adaptiveEnabled;
    private bool _emergencyBypass;
    private ProfileDefinition _activeProfile;
    private GlobalSettings _settings;
    private KeyCombo? _emergencyCombo;
    private Dictionary<KeyCombo, KeyMapping> _activeMappings = [];

    public KeyboardManager(
        IKeyboardHookAdapter hookAdapter,
        ISystemActionExecutor actionExecutor,
        ProfileDefinition initialProfile,
        GlobalSettings settings)
    {
        _hookAdapter = hookAdapter;
        _actionExecutor = actionExecutor;
        _activeProfile = initialProfile;
        _settings = settings;
        RebuildLookupTables();

        _hookAdapter.KeyIntercepted += OnKeyIntercepted;
    }

    public bool IsHookInstalled => _hookAdapter.IsInstalled;

    public event EventHandler? EmergencyBypassToggled;
    public event EventHandler? AdaptiveToggleRequested;
    public event EventHandler? DashboardRequested;
    public event EventHandler<string>? ActionFeedback;

    public void UpdateState(
        bool adaptiveEnabled,
        bool emergencyBypass,
        ProfileDefinition activeProfile,
        GlobalSettings settings)
    {
        bool shouldInstall;
        lock (_gate)
        {
            _adaptiveEnabled = adaptiveEnabled;
            _emergencyBypass = emergencyBypass;
            _activeProfile = activeProfile;
            _settings = settings;
            RebuildLookupTables();
            shouldInstall = _adaptiveEnabled;
        }

        // Keep hook installed whenever Adaptive Mode is ON (even during Emergency Bypass so the bypass
        // hotkey itself can toggle bypass back OFF!). Uninstall cleanly when Adaptive Mode is turned OFF.
        if (shouldInstall && !_hookAdapter.IsInstalled)
        {
            _hookAdapter.Install();
        }
        else if (!shouldInstall && _hookAdapter.IsInstalled)
        {
            _hookAdapter.Uninstall();
        }
    }

    /// <summary>
    /// Evaluates a single key event directly. Exposed publicly for deterministic unit testing.
    /// Returns true if the original key should be suppressed.
    /// </summary>
    public bool HandleKeyEvent(HookKeyEvent keyEvent)
    {
        // Never intercept synthetic keystrokes injected by ourselves (prevents feedback loops).
        if (keyEvent.IsInjectedBySelf)
        {
            return false;
        }

        // Only act on key-down events; let key-up pass through cleanly.
        if (!keyEvent.IsKeyDown)
        {
            return false;
        }

        // Always allow critical OS navigation and security shortcuts.
        if (IsCriticalOsShortcut(keyEvent))
        {
            return false;
        }

        KeyMapping? matchedMapping = null;
        bool isEmergencyHotkey = false;
        GlobalSettings settingsSnapshot;

        lock (_gate)
        {
            settingsSnapshot = _settings;

            var normalized = new KeyCombo(keyEvent.Modifiers, KeyCombo.NormalizeKeyName(keyEvent.KeyName));

            if (_emergencyCombo.HasValue && normalized.Equals(_emergencyCombo.Value))
            {
                isEmergencyHotkey = true;
            }
            else if (!_adaptiveEnabled || _emergencyBypass)
            {
                return false;
            }
            else if (_activeMappings.TryGetValue(normalized, out var mapping) && mapping.Enabled)
            {
                matchedMapping = mapping;
            }
        }

        if (isEmergencyHotkey)
        {
            EmergencyBypassToggled?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (matchedMapping is null)
        {
            return false;
        }

        DispatchMapping(matchedMapping, settingsSnapshot);
        return matchedMapping.SuppressOriginal;
    }

    private bool OnKeyIntercepted(HookKeyEvent keyEvent) => HandleKeyEvent(keyEvent);

    private void DispatchMapping(KeyMapping mapping, GlobalSettings settings)
    {
        switch (mapping.Action)
        {
            case ActionType.ToggleEmergencyBypass:
                EmergencyBypassToggled?.Invoke(this, EventArgs.Empty);
                break;
            case ActionType.ToggleAdaptive:
                AdaptiveToggleRequested?.Invoke(this, EventArgs.Empty);
                break;
            case ActionType.ShowDashboard:
                DashboardRequested?.Invoke(this, EventArgs.Empty);
                break;
            case ActionType.None:
                break;
            default:
                // Execute outside lock so hook callback never stalls waiting on UI/COM.
                Task.Run(() =>
                {
                    var feedback = _actionExecutor.Execute(mapping.Action, mapping.Value, settings);
                    if (!string.IsNullOrWhiteSpace(feedback))
                    {
                        ActionFeedback?.Invoke(this, feedback);
                    }
                });
                break;
        }
    }

    private void RebuildLookupTables()
    {
        _emergencyCombo = KeyCombo.TryParse(_settings.EmergencyBypassHotkey, out var emergency)
            ? emergency
            : null;

        var map = new Dictionary<KeyCombo, KeyMapping>();
        foreach (var mapping in _activeProfile.KeyMappings)
        {
            if (!mapping.Enabled)
            {
                continue;
            }

            if (KeyCombo.TryParse(mapping.Trigger, out var combo))
            {
                map[combo] = mapping;
            }
        }

        _activeMappings = map;
    }

    public static bool IsCriticalOsShortcut(HookKeyEvent keyEvent)
    {
        var key = KeyCombo.NormalizeKeyName(keyEvent.KeyName);
        var mods = keyEvent.Modifiers;

        // Never block standalone Windows key combos or Alt+Tab / Alt+F4 / Ctrl+Alt+Delete / Ctrl+Shift+Esc.
        if (mods.HasFlag(KeyModifiers.Win))
        {
            return true;
        }

        if (mods.HasFlag(KeyModifiers.Alt) &&
            (key.Equals("Tab", StringComparison.OrdinalIgnoreCase) ||
             key.Equals("F4", StringComparison.OrdinalIgnoreCase) ||
             key.Equals("Escape", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (mods.HasFlag(KeyModifiers.Control) && mods.HasFlag(KeyModifiers.Alt) &&
            key.Equals("Delete", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (mods.HasFlag(KeyModifiers.Control) && mods.HasFlag(KeyModifiers.Shift) &&
            key.Equals("Escape", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        _hookAdapter.KeyIntercepted -= OnKeyIntercepted;
        _hookAdapter.Uninstall();
    }
}
