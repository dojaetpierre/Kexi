// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Kexi.Core.Controller;
using Kexi.Core.Models;

namespace Kexi.App.Views;

/// <summary>
/// Contextual taskbar-docked overlay adapting its layout density per active profile:
/// Minimal (clean, low clutter for Movie), Compact (Default / Music), and Rich (Coding / Gaming).
/// </summary>
public partial class TaskbarHudWindow : Window
{
    private readonly AdaptiveSystemController _controller;
    private bool _allowClose;
    private string? _lastProfileSignature;
    private bool _userMoved;

    public TaskbarHudWindow(AdaptiveSystemController controller)
    {
        InitializeComponent();
        _controller = controller;
        SizeChanged += (_, _) =>
        {
            if (!_userMoved)
            {
                PositionBottomCenter();
            }
        };
        UpdateState(_controller.GetSnapshot());
    }

    public void UpdateState(RuntimeState state)
    {
        var profile = state.ActiveProfile;

        // Apply accent dot & badge text.
        var accent = state.EmergencyBypassActive
            ? System.Windows.Media.Color.FromRgb(245, 158, 11)
            : ParseColor(profile.AccentColor);

        BadgeDot.Fill = new SolidColorBrush(accent);
        BadgeText.Text = state.EmergencyBypassActive
            ? $"{profile.DisplayName} • BYPASS"
            : profile.DisplayName;

        // Adapt padding & visibility density.
        HudShell.Padding = profile.HudDensity switch
        {
            HudDensity.Minimal => new Thickness(10, 5, 10, 5),
            HudDensity.Rich => new Thickness(13, 8, 13, 8),
            _ => new Thickness(11, 6, 11, 6)
        };

        PlaybackPanel.Visibility = profile.ShowPlaybackControl ? Visibility.Visible : Visibility.Collapsed;
        VolumePanel.Visibility = profile.ShowVolumeControl ? Visibility.Visible : Visibility.Collapsed;
        BrightnessPanel.Visibility = profile.ShowBrightnessControl ? Visibility.Visible : Visibility.Collapsed;

        VolumeLabel.Text = state.IsMuted ? "MUTE" : $"{state.CurrentVolumePercent}%";
        MuteButton.Opacity = state.IsMuted ? 1.0 : 0.72;
        BrightnessLabel.Text = $"{state.CurrentBrightnessPercent}%";

        // Rebuild dynamic profile buttons only when the profile changes.
        string signature = $"{profile.Id}|{profile.HudDensity}|{string.Join(",", profile.HudActions.Select(a => a.Id + a.Label))}";
        if (!string.Equals(signature, _lastProfileSignature, StringComparison.Ordinal))
        {
            _lastProfileSignature = signature;
            RebuildActionButtons(profile);
        }

        if (!string.IsNullOrWhiteSpace(state.LastActionFeedback) && profile.HudDensity != HudDensity.Minimal)
        {
            FeedbackText.Text = state.LastActionFeedback;
            FeedbackText.Visibility = Visibility.Visible;
        }
        else
        {
            FeedbackText.Visibility = Visibility.Collapsed;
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
            e.Cancel = true;
            _controller.SetHudEnabled(false);
        }
        base.OnClosing(e);
    }

    private void RebuildActionButtons(ProfileDefinition profile)
    {
        ActionsPanel.Children.Clear();

        if (profile.HudActions.Count == 0 || profile.HudDensity == HudDensity.Minimal)
        {
            ActionsPanel.Visibility = Visibility.Collapsed;
            return;
        }

        ActionsPanel.Visibility = Visibility.Visible;
        var sep = new Border
        {
            Width = 1,
            Height = 18,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(54, 65, 90)),
            Margin = new Thickness(0, 0, 10, 0)
        };
        ActionsPanel.Children.Add(sep);

        foreach (var action in profile.HudActions)
        {
            var captured = action;
            var btn = new System.Windows.Controls.Button
            {
                Style = (Style)FindResource("HudButton"),
                Content = profile.HudDensity == HudDensity.Compact
                    ? action.Icon
                    : $"{action.Icon} {action.Label}".Trim(),
                ToolTip = string.IsNullOrWhiteSpace(action.Tooltip) ? action.Label : action.Tooltip,
                Margin = new Thickness(0, 0, 5, 0),
                Padding = profile.HudDensity == HudDensity.Compact
                    ? new Thickness(8, 4, 8, 4)
                    : new Thickness(10, 5, 10, 5)
            };
            btn.Click += (_, _) => _controller.ExecuteAction(captured.Action, captured.Value);
            ActionsPanel.Children.Add(btn);
        }
    }

    private void PositionBottomCenter()
    {
        var workArea = SystemParameters.WorkArea;
        double width = ActualWidth > 0 ? ActualWidth : 460;
        double height = ActualHeight > 0 ? ActualHeight : 48;
        Left = workArea.Left + (workArea.Width - width) / 2.0;
        Top = workArea.Bottom - height - 12;
    }

    private void OnDragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            _userMoved = true;
            DragMove();
        }
    }

    private void OnPrevClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.MediaPrevious);
    private void OnPlayPauseClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.MediaPlayPause);
    private void OnNextClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.MediaNext);
    private void OnVolDownClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.VolumeDown);
    private void OnVolUpClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.VolumeUp);
    private void OnMuteClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.VolumeMute);
    private void OnBrightDownClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.BrightnessDown);
    private void OnBrightUpClick(object sender, RoutedEventArgs e) => _controller.ExecuteAction(ActionType.BrightnessUp);

    private static System.Windows.Media.Color ParseColor(string? hex)
    {
        try
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex ?? "#4F8CFF");
        }
        catch
        {
            return System.Windows.Media.Color.FromRgb(79, 140, 255);
        }
    }
}
