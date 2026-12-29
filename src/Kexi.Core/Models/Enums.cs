// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Text.Json.Serialization;

namespace Kexi.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityType
{
    Default,
    Gaming,
    Music,
    Coding,
    Movie
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HudDensity
{
    Minimal,
    Compact,
    Rich
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActionType
{
    None,
    VolumeUp,
    VolumeDown,
    VolumeMute,
    MediaPlayPause,
    MediaNext,
    MediaPrevious,
    BrightnessUp,
    BrightnessDown,
    SendShortcut,
    LaunchProcess,
    CopyText,
    ToggleAdaptive,
    ToggleEmergencyBypass,
    ShowDashboard
}

[Flags]
public enum KeyModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
    Win = 8
}
