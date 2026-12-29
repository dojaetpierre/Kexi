// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

namespace Kexi.Core.Models;

/// <summary>
/// Immutable snapshot of the live runtime state shared across Mini Toggle, System Tray, HUD, and Dashboard.
/// </summary>
public sealed record RuntimeState(
    bool AdaptiveEnabled,
    bool EmergencyBypassActive,
    bool IsHookInstalled,
    bool IsHudVisible,
    bool IsMiniToggleVisible,
    ActivityType DetectedActivity,
    ActivityType? ManualOverride,
    ProfileDefinition ActiveProfile,
    ActivitySignal CurrentSignal,
    string MatchedRuleReason,
    double Confidence,
    int CurrentVolumePercent,
    bool IsMuted,
    int CurrentBrightnessPercent,
    bool IsBrightnessSupported,
    string? LastActionFeedback,
    string ConfigPath,
    string? LastConfigError);

/// <summary>
/// Parsed representation of a key event intercepted by the OS keyboard hook.
/// </summary>
public sealed record HookKeyEvent(
    int VirtualKeyCode,
    string KeyName,
    KeyModifiers Modifiers,
    bool IsKeyDown,
    bool IsInjectedBySelf);

/// <summary>
/// Parsed key combo (modifiers + key name) used by <see cref="Keyboard.KeyboardManager"/>.
/// </summary>
public readonly record struct KeyCombo(KeyModifiers Modifiers, string KeyName)
{
    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(KeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyName);
        return string.Join("+", parts);
    }

    public static bool TryParse(string? raw, out KeyCombo combo)
    {
        combo = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var tokens = raw.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return false;
        }

        var modifiers = KeyModifiers.None;
        string? keyName = null;

        foreach (var token in tokens)
        {
            switch (token.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= KeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= KeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= KeyModifiers.Shift;
                    break;
                case "win":
                case "meta":
                case "super":
                    modifiers |= KeyModifiers.Win;
                    break;
                default:
                    if (keyName is not null)
                    {
                        return false;
                    }
                    keyName = NormalizeKeyName(token);
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(keyName))
        {
            return false;
        }

        combo = new KeyCombo(modifiers, keyName);
        return true;
    }

    public static string NormalizeKeyName(string key)
    {
        var trimmed = key.Trim();
        return trimmed.ToLowerInvariant() switch
        {
            "spacebar" => "Space",
            "return" => "Enter",
            "esc" => "Escape",
            "pgup" => "PageUp",
            "pgdn" => "PageDown",
            "volup" => "VolumeUp",
            "voldown" => "VolumeDown",
            "volmute" => "VolumeMute",
            _ => trimmed.Length == 1 ? trimmed.ToUpperInvariant() : trimmed
        };
    }
}
