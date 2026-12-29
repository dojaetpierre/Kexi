// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

namespace Kexi.Windows;

/// <summary>
/// Reads and sets monitor brightness via Windows DDC/CI (<c>dxva2.dll</c>).
/// Falls back gracefully on virtualized or internal displays that do not expose DDC/CI.
/// </summary>
public sealed class WindowsBrightnessService
{
    private int _fallbackPercent = 80;
    private bool _ddcSupported = true;

    public bool IsHardwareSupported => _ddcSupported;

    public int GetBrightnessPercent()
    {
        if (TryWithPhysicalMonitor((hMon, _) =>
        {
            if (NativeMethods.GetMonitorBrightness(hMon, out uint min, out uint cur, out uint max) && max > min)
            {
                return (int)Math.Round(((double)(cur - min) / (max - min)) * 100.0);
            }
            return -1;
        }, out int result) && result >= 0)
        {
            _ddcSupported = true;
            _fallbackPercent = result;
            return result;
        }

        _ddcSupported = false;
        return _fallbackPercent;
    }

    public int AdjustBrightness(int deltaPercent)
    {
        int current = GetBrightnessPercent();
        int target = Math.Clamp(current + deltaPercent, 0, 100);

        if (TryWithPhysicalMonitor((hMon, _) =>
        {
            if (!NativeMethods.GetMonitorBrightness(hMon, out uint min, out uint _, out uint max) || max <= min)
            {
                return -1;
            }

            uint nativeTarget = min + (uint)Math.Round((target / 100.0) * (max - min));
            return NativeMethods.SetMonitorBrightness(hMon, nativeTarget) ? target : -1;
        }, out int result) && result >= 0)
        {
            _ddcSupported = true;
            _fallbackPercent = result;
            return result;
        }

        _ddcSupported = false;
        _fallbackPercent = target;
        return target;
    }

    private static bool TryWithPhysicalMonitor(Func<nint, NativeMethods.PHYSICAL_MONITOR, int> action, out int value)
    {
        value = -1;
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == 0)
            {
                return false;
            }

            var hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMonitor == 0)
            {
                return false;
            }

            if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) || count == 0)
            {
                return false;
            }

            var monitors = new NativeMethods.PHYSICAL_MONITOR[count];
            if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors))
            {
                return false;
            }

            try
            {
                value = action(monitors[0].hPhysicalMonitor, monitors[0]);
                return true;
            }
            finally
            {
                NativeMethods.DestroyPhysicalMonitors(count, monitors);
            }
        }
        catch
        {
            return false;
        }
    }
}
