// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Windows;

/// <summary>
/// Captures the active Windows foreground window title, process name, executable path, and fullscreen state.
/// </summary>
public sealed class Win32WindowContextProvider : IWindowContextProvider
{
    public ActivitySignal CaptureCurrentSignal()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == 0)
        {
            return ActivitySignal.Empty;
        }

        string title = ReadWindowTitle(hwnd);
        string processName = string.Empty;
        string exePath = string.Empty;

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid != 0)
        {
            try
            {
                using var process = Process.GetProcessById((int)pid);
                processName = process.ProcessName;
                try
                {
                    exePath = process.MainModule?.FileName ?? string.Empty;
                }
                catch
                {
                    // Protected or elevated process; ProcessName is still usable.
                }
            }
            catch
            {
                // Process exited between GetForegroundWindow and GetProcessById.
            }
        }

        bool isFullscreen = IsWindowFullscreen(hwnd);

        return new ActivitySignal(
            ProcessName: processName,
            WindowTitle: title,
            ExecutablePath: exePath,
            IsFullscreen: isFullscreen,
            Timestamp: DateTimeOffset.UtcNow);
    }

    private static string ReadWindowTitle(nint hwnd)
    {
        int length = NativeMethods.GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(length + 1);
        _ = NativeMethods.GetWindowText(hwnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private static bool IsWindowFullscreen(nint hwnd)
    {
        if (!NativeMethods.GetWindowRect(hwnd, out var windowRect))
        {
            return false;
        }

        var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor == 0)
        {
            return false;
        }

        var info = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        var m = info.rcMonitor;
        const int tolerance = 2;
        return windowRect.Left <= m.Left + tolerance
            && windowRect.Top <= m.Top + tolerance
            && windowRect.Right >= m.Right - tolerance
            && windowRect.Bottom >= m.Bottom - tolerance;
    }
}
