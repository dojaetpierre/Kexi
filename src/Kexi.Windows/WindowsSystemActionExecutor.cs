// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Diagnostics;
using System.Runtime.InteropServices;
using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Windows;

/// <summary>
/// Executes Windows audio, media, brightness, shortcut (<c>SendInput</c>), clipboard, and process actions.
/// </summary>
public sealed class WindowsSystemActionExecutor : ISystemActionExecutor
{
    private readonly WindowsAudioService _audio = new();
    private readonly WindowsBrightnessService _brightness = new();

    public bool IsBrightnessSupported => _brightness.IsHardwareSupported;

    public int GetVolumePercent() => _audio.GetVolumePercent();
    public bool IsMuted() => _audio.IsMuted();
    public int AdjustVolume(int deltaPercent) => _audio.AdjustVolume(deltaPercent);
    public bool ToggleMute() => _audio.ToggleMute();

    public void MediaPlayPause() => SendVirtualKeyTap(NativeMethods.VK_MEDIA_PLAY_PAUSE, extended: true);
    public void MediaNext() => SendVirtualKeyTap(NativeMethods.VK_MEDIA_NEXT_TRACK, extended: true);
    public void MediaPrevious() => SendVirtualKeyTap(NativeMethods.VK_MEDIA_PREV_TRACK, extended: true);

    public int GetBrightnessPercent() => _brightness.GetBrightnessPercent();
    public int AdjustBrightness(int deltaPercent) => _brightness.AdjustBrightness(deltaPercent);

    public bool SendShortcut(string shortcut)
    {
        if (!KeyCombo.TryParse(shortcut, out var combo))
        {
            return false;
        }

        if (!NativeMethods.TryNameToVirtualKey(combo.KeyName, out ushort mainVk))
        {
            return false;
        }

        var inputs = new List<NativeMethods.INPUT>(10);

        if (combo.Modifiers.HasFlag(KeyModifiers.Control)) inputs.Add(CreateKeyInput(NativeMethods.VK_CONTROL, keyUp: false));
        if (combo.Modifiers.HasFlag(KeyModifiers.Alt)) inputs.Add(CreateKeyInput(NativeMethods.VK_MENU, keyUp: false));
        if (combo.Modifiers.HasFlag(KeyModifiers.Shift)) inputs.Add(CreateKeyInput(NativeMethods.VK_SHIFT, keyUp: false));
        if (combo.Modifiers.HasFlag(KeyModifiers.Win)) inputs.Add(CreateKeyInput(NativeMethods.VK_LWIN, keyUp: false, extended: true));

        inputs.Add(CreateKeyInput(mainVk, keyUp: false));
        inputs.Add(CreateKeyInput(mainVk, keyUp: true));

        if (combo.Modifiers.HasFlag(KeyModifiers.Win)) inputs.Add(CreateKeyInput(NativeMethods.VK_LWIN, keyUp: true, extended: true));
        if (combo.Modifiers.HasFlag(KeyModifiers.Shift)) inputs.Add(CreateKeyInput(NativeMethods.VK_SHIFT, keyUp: true));
        if (combo.Modifiers.HasFlag(KeyModifiers.Alt)) inputs.Add(CreateKeyInput(NativeMethods.VK_MENU, keyUp: true));
        if (combo.Modifiers.HasFlag(KeyModifiers.Control)) inputs.Add(CreateKeyInput(NativeMethods.VK_CONTROL, keyUp: true));

        var array = inputs.ToArray();
        return NativeMethods.SendInput((uint)array.Length, array, Marshal.SizeOf<NativeMethods.INPUT>()) == array.Length;
    }

    public bool LaunchProcess(string commandOrPath)
    {
        if (string.IsNullOrWhiteSpace(commandOrPath))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = commandOrPath,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool CopyText(string text)
    {
        if (text is null)
        {
            return false;
        }

        const uint cfUnicodeText = 13;
        const uint gmemMoveable = 0x0002;

        if (!NativeMethods.OpenClipboard(0))
        {
            return false;
        }

        try
        {
            NativeMethods.EmptyClipboard();
            int byteCount = (text.Length + 1) * sizeof(char);
            var hGlobal = NativeMethods.GlobalAlloc(gmemMoveable, (nuint)byteCount);
            if (hGlobal == 0)
            {
                return false;
            }

            var target = NativeMethods.GlobalLock(hGlobal);
            if (target == 0)
            {
                return false;
            }

            try
            {
                Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
                Marshal.WriteInt16(target, text.Length * sizeof(char), 0);
            }
            finally
            {
                NativeMethods.GlobalUnlock(hGlobal);
            }

            return NativeMethods.SetClipboardData(cfUnicodeText, hGlobal) != 0;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    public string Execute(ActionType action, string? value, GlobalSettings settings)
    {
        int volumeStep = int.TryParse(value, out var customStep) ? customStep : settings.VolumeStep;
        int brightnessStep = int.TryParse(value, out var customBright) ? customBright : settings.BrightnessStep;

        return action switch
        {
            ActionType.VolumeUp => $"Volume {AdjustVolume(Math.Abs(volumeStep))}%",
            ActionType.VolumeDown => $"Volume {AdjustVolume(-Math.Abs(volumeStep))}%",
            ActionType.VolumeMute => ToggleMute() ? "Audio muted" : "Audio unmuted",
            ActionType.MediaPlayPause => ExecuteVoid(MediaPlayPause, "Play / Pause"),
            ActionType.MediaNext => ExecuteVoid(MediaNext, "Next track"),
            ActionType.MediaPrevious => ExecuteVoid(MediaPrevious, "Previous track"),
            ActionType.BrightnessUp => FormatBrightness(AdjustBrightness(Math.Abs(brightnessStep))),
            ActionType.BrightnessDown => FormatBrightness(AdjustBrightness(-Math.Abs(brightnessStep))),
            ActionType.SendShortcut => SendShortcut(value ?? string.Empty)
                ? $"Sent {value}"
                : $"Failed shortcut: {value}",
            ActionType.LaunchProcess => LaunchProcess(value ?? string.Empty)
                ? $"Launched {value}"
                : $"Failed to launch: {value}",
            ActionType.CopyText => CopyText(value ?? string.Empty)
                ? "Copied to clipboard"
                : "Clipboard copy failed",
            _ => string.Empty
        };
    }

    private string FormatBrightness(int level)
    {
        return _brightness.IsHardwareSupported
            ? $"Brightness {level}%"
            : $"Brightness {level}% (DDC/CI unavailable on this display)";
    }

    private static string ExecuteVoid(Action op, string label)
    {
        op();
        return label;
    }

    private static void SendVirtualKeyTap(ushort vk, bool extended = false)
    {
        var inputs = new[]
        {
            CreateKeyInput(vk, keyUp: false, extended: extended),
            CreateKeyInput(vk, keyUp: true, extended: extended)
        };
        NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static NativeMethods.INPUT CreateKeyInput(ushort vk, bool keyUp, bool extended = false)
    {
        uint flags = 0;
        if (extended) flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;
        if (keyUp) flags |= NativeMethods.KEYEVENTF_KEYUP;

        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = NativeMethods.SelfInjectedTag
                }
            }
        };
    }
}
