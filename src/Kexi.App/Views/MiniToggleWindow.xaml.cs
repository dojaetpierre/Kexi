// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Kexi.Core.Controller;
using Kexi.Core.Models;

namespace Kexi.App.Views;

public partial class MiniToggleWindow : Window
{
    private readonly AdaptiveSystemController _controller;
    private bool _allowClose;
    private bool _updatingUi;

    public MiniToggleWindow(AdaptiveSystemController controller)
    {
        InitializeComponent();
        _controller = controller;
        PositionNearBottomRight();
        UpdateState(_controller.GetSnapshot());
    }

    public void UpdateState(RuntimeState state)
    {
        _updatingUi = true;
        try
        {
            AdaptiveSwitch.IsChecked = state.AdaptiveEnabled;
            ModeLabel.Text = state.ActiveProfile.DisplayName;

            if (!state.AdaptiveEnabled)
            {
                StatusLabel.Text = "Adaptive OFF";
                ModeDot.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 130, 150));
            }
            else if (state.EmergencyBypassActive)
            {
                StatusLabel.Text = "BYPASS ACTIVE";
                ModeDot.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 158, 11));
            }
            else
            {
                StatusLabel.Text = state.ManualOverride.HasValue ? "Manual Mode" : "Adaptive ON";
                ModeDot.Fill = ParseBrush(state.ActiveProfile.AccentColor);
            }
        }
        finally
        {
            _updatingUi = false;
        }
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            // Hide instead of destroying when user clicks Alt+F4 or system close.
            e.Cancel = true;
            _controller.SetMiniToggleVisible(false);
        }
        base.OnClosing(e);
    }

    private void PositionNearBottomRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 16;
        Top = workArea.Bottom - Height - 14;
    }

    private void OnDragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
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

    private void OnOpenDashboardClicked(object sender, RoutedEventArgs e)
    {
        _controller.RequestDashboard();
    }

    private static System.Windows.Media.Brush ParseBrush(string? hex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex ?? "#2ECC71");
            return new SolidColorBrush(color);
        }
        catch
        {
            return new SolidColorBrush(System.Windows.Media.Color.FromRgb(46, 204, 113));
        }
    }
}
