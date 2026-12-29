// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Text.Json.Serialization;

namespace Kexi.Core.Models;

public sealed class AppConfig
{
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = "1.0";

    [JsonPropertyName("settings")]
    public GlobalSettings Settings { get; set; } = new();

    [JsonPropertyName("rules")]
    public List<RuleDefinition> Rules { get; set; } = [];

    [JsonPropertyName("profiles")]
    public List<ProfileDefinition> Profiles { get; set; } = [];
}

public sealed class GlobalSettings
{
    [JsonPropertyName("pollIntervalMs")]
    public int PollIntervalMs { get; set; } = 350;

    [JsonPropertyName("debounceMs")]
    public int DebounceMs { get; set; } = 600;

    [JsonPropertyName("adaptiveEnabledOnStart")]
    public bool AdaptiveEnabledOnStart { get; set; } = true;

    [JsonPropertyName("showMiniToggleOnStart")]
    public bool ShowMiniToggleOnStart { get; set; } = true;

    [JsonPropertyName("showTaskbarHudWhenAdaptive")]
    public bool ShowTaskbarHudWhenAdaptive { get; set; } = true;

    [JsonPropertyName("openDashboardOnStart")]
    public bool OpenDashboardOnStart { get; set; } = false;

    [JsonPropertyName("emergencyBypassHotkey")]
    public string EmergencyBypassHotkey { get; set; } = "Ctrl+Alt+Shift+B";

    [JsonPropertyName("volumeStep")]
    public int VolumeStep { get; set; } = 5;

    [JsonPropertyName("brightnessStep")]
    public int BrightnessStep { get; set; } = 10;
}

public sealed class RuleDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public int Priority { get; set; } = 100;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("targetProfile")]
    public string TargetProfile { get; set; } = "default";

    [JsonPropertyName("activity")]
    public ActivityType Activity { get; set; } = ActivityType.Default;

    [JsonPropertyName("processNames")]
    public List<string> ProcessNames { get; set; } = [];

    [JsonPropertyName("titleContains")]
    public List<string> TitleContains { get; set; } = [];

    [JsonPropertyName("titleRegex")]
    public string? TitleRegex { get; set; }

    [JsonPropertyName("requireFullscreen")]
    public bool? RequireFullscreen { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
}

public sealed class ProfileDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [JsonPropertyName("activity")]
    public ActivityType Activity { get; set; } = ActivityType.Default;

    [JsonPropertyName("accentColor")]
    public string AccentColor { get; set; } = "#4F8CFF";

    [JsonPropertyName("hudDensity")]
    public HudDensity HudDensity { get; set; } = HudDensity.Compact;

    [JsonPropertyName("showVolumeControl")]
    public bool ShowVolumeControl { get; set; } = true;

    [JsonPropertyName("showPlaybackControl")]
    public bool ShowPlaybackControl { get; set; } = true;

    [JsonPropertyName("showBrightnessControl")]
    public bool ShowBrightnessControl { get; set; } = false;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("keyMappings")]
    public List<KeyMapping> KeyMappings { get; set; } = [];

    [JsonPropertyName("hudActions")]
    public List<HudAction> HudActions { get; set; } = [];
}

public sealed class KeyMapping
{
    [JsonPropertyName("trigger")]
    public string Trigger { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public ActionType Action { get; set; } = ActionType.None;

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonPropertyName("suppressOriginal")]
    public bool SuppressOriginal { get; set; } = true;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;
}

public sealed class HudAction
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = "•";

    [JsonPropertyName("action")]
    public ActionType Action { get; set; } = ActionType.None;

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonPropertyName("tooltip")]
    public string Tooltip { get; set; } = string.Empty;
}
