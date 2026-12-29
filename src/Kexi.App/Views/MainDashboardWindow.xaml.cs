// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Kexi.Core.Controller;
using Kexi.Core.Models;

namespace Kexi.App.Views;

/// <summary>
/// Optional management dashboard. Closing this window NEVER disables Adaptive Mode,
/// keyboard hooks, Mini Toggle Window, System Tray icon, or Taskbar HUD.
/// </summary>
public partial class MainDashboardWindow : Window
{
    private readonly AdaptiveSystemController _controller;
    private bool _updatingUi;
    private string _currentConfigPath = string.Empty;

    public MainDashboardWindow(AdaptiveSystemController controller)
    {
        InitializeComponent();
        _controller = controller;
        UpdateState(_controller.GetSnapshot());
    }

    public void UpdateState(RuntimeState state)
    {
        _updatingUi = true;
        try
        {
            _currentConfigPath = state.ConfigPath;
            AdaptiveSwitch.IsChecked = state.AdaptiveEnabled;
            BypassButton.Content = state.EmergencyBypassActive ? "Resume Keys (Bypass ON)" : "Emergency Bypass";

            ActiveProfileText.Text = state.ActiveProfile.DisplayName;
            DensityBadge.Text = $"HUD: {state.ActiveProfile.HudDensity}";
            ModeDot.Fill = ParseBrush(state.ActiveProfile.AccentColor);

            string proc = string.IsNullOrWhiteSpace(state.CurrentSignal.ProcessName)
                ? "(none)"
                : state.CurrentSignal.ProcessName;
            string fs = state.CurrentSignal.IsFullscreen ? " [Fullscreen]" : string.Empty;
            ForegroundProcessText.Text = $"Process: {proc}{fs}";
            WindowTitleText.Text = $"Title: {(string.IsNullOrWhiteSpace(state.CurrentSignal.WindowTitle) ? "—" : state.CurrentSignal.WindowTitle)}";
            RuleReasonText.Text = $"Rule: {state.MatchedRuleReason} ({state.Confidence:P0})";

            MappingsGrid.ItemsSource = state.ActiveProfile.KeyMappings
                .Where(m => m.Enabled)
                .ToList();

            string hookStatus = state.IsHookInstalled ? "Installed" : "Uninstalled";
            string configErr = string.IsNullOrWhiteSpace(state.LastConfigError)
                ? string.Empty
                : $"  |  Config error: {state.LastConfigError}";
            FooterStatusText.Text =
                $"Hook: {hookStatus}  |  Bypass Hotkey: {_controller.Config.Settings.EmergencyBypassHotkey}  |  Config: {Path.GetFileName(state.ConfigPath)}{configErr}";
        }
        finally
        {
            _updatingUi = false;
        }
    }

    private void OnAdaptiveSwitchClicked(object sender, RoutedEventArgs e)
    {
        if (_updatingUi)
        {
            return;
        }
        _controller.SetAdaptiveMode(AdaptiveSwitch.IsChecked == true);
    }

    private void OnBypassClicked(object sender, RoutedEventArgs e) => _controller.ToggleEmergencyBypass();
    private void OnOverrideAuto(object sender, RoutedEventArgs e) => _controller.SetManualOverride(null);
    private void OnOverrideGaming(object sender, RoutedEventArgs e) => _controller.SetManualOverride(ActivityType.Gaming);
    private void OnOverrideMusic(object sender, RoutedEventArgs e) => _controller.SetManualOverride(ActivityType.Music);
    private void OnOverrideCoding(object sender, RoutedEventArgs e) => _controller.SetManualOverride(ActivityType.Coding);
    private void OnOverrideMovie(object sender, RoutedEventArgs e) => _controller.SetManualOverride(ActivityType.Movie);
    private void OnOverrideDefault(object sender, RoutedEventArgs e) => _controller.SetManualOverride(ActivityType.Default);

    private void OnToggleMiniClicked(object sender, RoutedEventArgs e)
    {
        var snap = _controller.GetSnapshot();
        _controller.SetMiniToggleVisible(!snap.IsMiniToggleVisible);
    }

    private void OnToggleHudClicked(object sender, RoutedEventArgs e)
    {
        var snap = _controller.GetSnapshot();
        _controller.SetHudEnabled(!snap.IsHudVisible);
    }

    private void OnReloadConfigClicked(object sender, RoutedEventArgs e) => _controller.ReloadConfig();

    private void OnOpenConfigClicked(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentConfigPath) || !File.Exists(_currentConfigPath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _currentConfigPath,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell launch error.
        }
    }

    private static System.Windows.Media.Brush ParseBrush(string? hex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex ?? "#4F8CFF");
            return new SolidColorBrush(color);
        }
        catch
        {
            return new SolidColorBrush(System.Windows.Media.Color.FromRgb(79, 140, 255));
        }
    }
}
