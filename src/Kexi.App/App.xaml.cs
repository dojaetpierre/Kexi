// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.IO;
using System.Windows;
using Kexi.App.Services;
using Kexi.App.Views;
using Kexi.Core.Controller;
using Kexi.Core.Customization;
using Kexi.Core.Models;
using Kexi.Windows;

namespace Kexi.App;

public partial class App : System.Windows.Application
{
    private AdaptiveSystemController? _controller;
    private TrayIconManager? _trayIcon;
    private MiniToggleWindow? _miniToggleWindow;
    private TaskbarHudWindow? _hudWindow;
    private MainDashboardWindow? _dashboardWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string configPath = ResolveConfigPath();
        var configService = new JsonConfigService(configPath);
        try
        {
            configService.Load();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Could not load configuration from:\n{configPath}\n\n{ex.Message}\n\nKexi will start with a safe Default profile.",
                "Kexi Configuration Warning",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        var contextProvider = new Win32WindowContextProvider();
        var hookAdapter = new Win32KeyboardHookAdapter();
        var actionExecutor = new WindowsSystemActionExecutor();

        _controller = new AdaptiveSystemController(
            configService,
            contextProvider,
            hookAdapter,
            actionExecutor);

        // Independent lifecycle windows & system tray.
        _miniToggleWindow = new MiniToggleWindow(_controller);
        _hudWindow = new TaskbarHudWindow(_controller);
        _trayIcon = new TrayIconManager(
            _controller,
            openDashboard: ShowDashboard,
            toggleMiniToggle: ToggleMiniToggle,
            toggleHud: ToggleHud,
            exitApp: ExitApplication);

        _controller.StateChanged += OnControllerStateChanged;
        _controller.DashboardRequested += (_, _) => Dispatcher.Invoke(ShowDashboard);

        _controller.Start();

        var initial = _controller.GetSnapshot();
        ApplyWindowVisibility(initial);

        if (_controller.Config.Settings.OpenDashboardOnStart)
        {
            ShowDashboard();
        }
    }

    private void OnControllerStateChanged(object? sender, RuntimeState state)
    {
        Dispatcher.Invoke(() =>
        {
            ApplyWindowVisibility(state);
            _trayIcon?.UpdateState(state);
            _miniToggleWindow?.UpdateState(state);
            _hudWindow?.UpdateState(state);
            _dashboardWindow?.UpdateState(state);
        });
    }

    private void ApplyWindowVisibility(RuntimeState state)
    {
        if (_miniToggleWindow is not null)
        {
            if (state.IsMiniToggleVisible && !_miniToggleWindow.IsVisible)
            {
                _miniToggleWindow.Show();
            }
            else if (!state.IsMiniToggleVisible && _miniToggleWindow.IsVisible)
            {
                _miniToggleWindow.Hide();
            }
        }

        if (_hudWindow is not null)
        {
            if (state.IsHudVisible && !_hudWindow.IsVisible)
            {
                _hudWindow.Show();
            }
            else if (!state.IsHudVisible && _hudWindow.IsVisible)
            {
                _hudWindow.Hide();
            }
        }
    }

    private void ShowDashboard()
    {
        if (_controller is null)
        {
            return;
        }

        if (_dashboardWindow is null)
        {
            _dashboardWindow = new MainDashboardWindow(_controller);
            _dashboardWindow.Closed += (_, _) => _dashboardWindow = null;
        }

        if (!_dashboardWindow.IsVisible)
        {
            _dashboardWindow.Show();
        }

        if (_dashboardWindow.WindowState == WindowState.Minimized)
        {
            _dashboardWindow.WindowState = WindowState.Normal;
        }

        _dashboardWindow.Activate();
        _dashboardWindow.UpdateState(_controller.GetSnapshot());
    }

    private void ToggleMiniToggle()
    {
        if (_controller is null)
        {
            return;
        }

        bool current = _controller.GetSnapshot().IsMiniToggleVisible;
        _controller.SetMiniToggleVisible(!current);
    }

    private void ToggleHud()
    {
        if (_controller is null)
        {
            return;
        }

        var snapshot = _controller.GetSnapshot();
        _controller.SetHudEnabled(!snapshot.IsHudVisible);
    }

    private void ExitApplication()
    {
        _trayIcon?.Dispose();
        _controller?.Dispose();
        _miniToggleWindow?.ForceClose();
        _hudWindow?.ForceClose();
        _dashboardWindow?.Close();
        Shutdown();
    }

    private static string ResolveConfigPath()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "config", "profiles.json"),
            Path.Combine(Environment.CurrentDirectory, "config", "profiles.json")
        };

        return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _controller?.Dispose();
        base.OnExit(e);
    }
}
