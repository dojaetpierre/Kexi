// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Diagnostics;
using System.Runtime.InteropServices;
using Kexi.Core.Interfaces;
using Kexi.Core.Models;

namespace Kexi.Windows;

/// <summary>
/// Installs a Win32 <c>WH_KEYBOARD_LL</c> hook on a dedicated background message-pump thread
/// so keyboard interception remains responsive and never freezes the UI thread.
/// </summary>
public sealed class Win32KeyboardHookAdapter : IKeyboardHookAdapter
{
    private readonly object _gate = new();
    private Thread? _hookThread;
    private uint _hookThreadId;
    private nint _hookHandle;
    private NativeMethods.LowLevelKeyboardProc? _hookProc;
    private volatile bool _isInstalled;

    public bool IsInstalled => _isInstalled;

    public event Func<HookKeyEvent, bool>? KeyIntercepted;

    public bool Install()
    {
        lock (_gate)
        {
            if (_isInstalled)
            {
                return true;
            }

            using var ready = new ManualResetEventSlim(false);
            bool succeeded = false;

            _hookThread = new Thread(() =>
            {
                _hookThreadId = NativeMethods.GetCurrentThreadId();
                _hookProc = HookCallback;

                using var curProcess = Process.GetCurrentProcess();
                using var curModule = curProcess.MainModule;
                nint moduleHandle = curModule is not null
                    ? NativeMethods.GetModuleHandle(curModule.ModuleName)
                    : 0;

                _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);
                succeeded = _hookHandle != 0;
                _isInstalled = succeeded;
                ready.Set();

                if (!succeeded)
                {
                    return;
                }

                while (NativeMethods.GetMessage(out var msg, 0, 0, 0) > 0)
                {
                    NativeMethods.TranslateMessage(ref msg);
                    NativeMethods.DispatchMessage(ref msg);
                }

                if (_hookHandle != 0)
                {
                    NativeMethods.UnhookWindowsHookEx(_hookHandle);
                    _hookHandle = 0;
                }
                _isInstalled = false;
            })
            {
                IsBackground = true,
                Name = "Kexi.LowLevelKeyboardHook"
            };

            _hookThread.Start();
            ready.Wait(TimeSpan.FromSeconds(2));
            return succeeded;
        }
    }

    public void Uninstall()
    {
        Thread? thread;
        uint threadId;

        lock (_gate)
        {
            if (!_isInstalled && _hookThread is null)
            {
                return;
            }

            thread = _hookThread;
            threadId = _hookThreadId;
            _hookThread = null;
            _hookThreadId = 0;
        }

        if (threadId != 0)
        {
            NativeMethods.PostThreadMessage(threadId, NativeMethods.WM_QUIT, 0, 0);
        }

        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
        {
            thread.Join(TimeSpan.FromSeconds(1));
        }

        _isInstalled = false;
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            bool isKeyDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
            bool isKeyUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

            if (isKeyDown || isKeyUp)
            {
                var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);

                var keyEvent = new HookKeyEvent(
                    VirtualKeyCode: (int)info.vkCode,
                    KeyName: NativeMethods.VirtualKeyToName(info.vkCode),
                    Modifiers: GetActiveModifiers(),
                    IsKeyDown: isKeyDown,
                    IsInjectedBySelf: info.dwExtraInfo == NativeMethods.SelfInjectedTag);

                var handlers = KeyIntercepted;
                if (handlers is not null)
                {
                    try
                    {
                        if (handlers(keyEvent))
                        {
                            return 1; // Suppress original key press.
                        }
                    }
                    catch
                    {
                        // Never leave keyboard stuck on an unexpected exception.
                    }
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static KeyModifiers GetActiveModifiers()
    {
        var mods = KeyModifiers.None;
        if (NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL))
        {
            mods |= KeyModifiers.Control;
        }

        if (NativeMethods.IsKeyDown(NativeMethods.VK_MENU) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_LMENU) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_RMENU))
        {
            mods |= KeyModifiers.Alt;
        }

        if (NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT))
        {
            mods |= KeyModifiers.Shift;
        }

        if (NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) ||
            NativeMethods.IsKeyDown(NativeMethods.VK_RWIN))
        {
            mods |= KeyModifiers.Win;
        }

        return mods;
    }

    public void Dispose()
    {
        Uninstall();
    }
}
