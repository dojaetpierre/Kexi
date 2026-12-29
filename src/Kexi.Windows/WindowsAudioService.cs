// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Runtime.InteropServices;

namespace Kexi.Windows;

/// <summary>
/// Controls the Windows default audio endpoint master volume and mute state via Core Audio COM interop
/// (<c>IAudioEndpointVolume</c>), with graceful fallback if unavailable.
/// </summary>
public sealed class WindowsAudioService
{
    private const int CLSCTX_ALL = 23;
    private const int ERender = 0;
    private const int ERoleMultimedia = 1;

    private int _fallbackVolume = 50;
    private bool _fallbackMuted;

    public int GetVolumePercent()
    {
        var endpoint = TryGetEndpointVolume();
        if (endpoint is null)
        {
            return _fallbackVolume;
        }

        try
        {
            endpoint.GetMasterVolumeLevelScalar(out float level);
            return (int)Math.Round(Math.Clamp(level, 0f, 1f) * 100f);
        }
        catch
        {
            return _fallbackVolume;
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    public bool IsMuted()
    {
        var endpoint = TryGetEndpointVolume();
        if (endpoint is null)
        {
            return _fallbackMuted;
        }

        try
        {
            endpoint.GetMute(out bool muted);
            return muted;
        }
        catch
        {
            return _fallbackMuted;
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    public int SetVolumePercent(int percent)
    {
        int clamped = Math.Clamp(percent, 0, 100);
        var endpoint = TryGetEndpointVolume();
        if (endpoint is null)
        {
            _fallbackVolume = clamped;
            return clamped;
        }

        try
        {
            var guid = Guid.Empty;
            endpoint.SetMasterVolumeLevelScalar(clamped / 100f, ref guid);
            return clamped;
        }
        catch
        {
            _fallbackVolume = clamped;
            return clamped;
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    public int AdjustVolume(int deltaPercent)
    {
        int current = GetVolumePercent();
        return SetVolumePercent(current + deltaPercent);
    }

    public bool ToggleMute()
    {
        var endpoint = TryGetEndpointVolume();
        if (endpoint is null)
        {
            _fallbackMuted = !_fallbackMuted;
            return _fallbackMuted;
        }

        try
        {
            endpoint.GetMute(out bool muted);
            bool next = !muted;
            var guid = Guid.Empty;
            endpoint.SetMute(next, ref guid);
            return next;
        }
        catch
        {
            _fallbackMuted = !_fallbackMuted;
            return _fallbackMuted;
        }
        finally
        {
            Marshal.ReleaseComObject(endpoint);
        }
    }

    private static IAudioEndpointVolume? TryGetEndpointVolume()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            int hr = enumerator.GetDefaultAudioEndpoint(ERender, ERoleMultimedia, out device);
            if (hr != 0 || device is null)
            {
                return null;
            }

            var iid = typeof(IAudioEndpointVolume).GUID;
            hr = device.Activate(ref iid, CLSCTX_ALL, 0, out object obj);
            if (hr != 0 || obj is not IAudioEndpointVolume volume)
            {
                return null;
            }

            return volume;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(nint pNotify);
        int UnregisterControlChangeNotify(nint pNotify);
        int GetChannelCount(out int pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
