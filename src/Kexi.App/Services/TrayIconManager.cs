// Copyright (c) 2026 [Your Name or Organization]
// Licensed under the MIT License. See LICENSE file in the project root.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Kexi.Core.Controller;
using Kexi.Core.Models;

namespace Kexi.App.Services;

/// <summary>
/// Independent Windows System Tray controller with live Adaptive Mode ON/OFF switch,
/// manual mode overrides, Mini Toggle / Taskbar HUD toggles, Dashboard launcher, and Exit.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private readonly AdaptiveSystemController _controller;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _adaptiveItem;
    private readonly ToolStripMenuItem _bypassItem;
    private readonly ToolStripMenuItem _modeHeaderItem;
    private readonly ToolStripMenuItem _miniToggleItem;
    private readonly ToolStripMenuItem _hudItem;
    private readonly Dictionary<ActivityType, ToolStripMenuItem> _overrideItems = [];
    private readonly ToolStripMenuItem _autoOverrideItem;
    private Icon? _currentIcon;

    public TrayIconManager(
        AdaptiveSystemController controller,
        Action openDashboard,
        Action toggleMiniToggle,
        Action toggleHud,
        Action exitApp)
    {
        _controller = controller;

        var menu = new ContextMenuStrip();

        _modeHeaderItem = new ToolStripMenuItem("Kexi — Default") { Enabled = false };
        menu.Items.Add(_modeHeaderItem);
        menu.Items.Add(new ToolStripSeparator());

        _adaptiveItem = new ToolStripMenuItem("Adaptive Mode") { CheckOnClick = false };
        _adaptiveItem.Click += (_, _) => _controller.ToggleAdaptiveMode();
        menu.Items.Add(_adaptiveItem);

        _bypassItem = new ToolStripMenuItem("Emergency Bypass") { CheckOnClick = false };
        _bypassItem.Click += (_, _) => _controller.ToggleEmergencyBypass();
        menu.Items.Add(_bypassItem);

        menu.Items.Add(new ToolStripSeparator());

        var overrideMenu = new ToolStripMenuItem("Active Mode Override");
        _autoOverrideItem = new ToolStripMenuItem("Auto (Rule-Based)");
        _autoOverrideItem.Click += (_, _) => _controller.SetManualOverride(null);
        overrideMenu.DropDownItems.Add(_autoOverrideItem);
        overrideMenu.DropDownItems.Add(new ToolStripSeparator());

        foreach (var activity in Enum.GetValues<ActivityType>())
        {
            var captured = activity;
            var item = new ToolStripMenuItem(activity.ToString());
            item.Click += (_, _) => _controller.SetManualOverride(captured);
            _overrideItems[activity] = item;
            overrideMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(overrideMenu);

        menu.Items.Add(new ToolStripSeparator());

        _miniToggleItem = new ToolStripMenuItem("Show Mini Toggle Window");
        _miniToggleItem.Click += (_, _) => toggleMiniToggle();
        menu.Items.Add(_miniToggleItem);

        _hudItem = new ToolStripMenuItem("Show Taskbar HUD");
        _hudItem.Click += (_, _) => toggleHud();
        menu.Items.Add(_hudItem);

        var dashboardItem = new ToolStripMenuItem("Open Main Dashboard");
        dashboardItem.Font = new Font(dashboardItem.Font, FontStyle.Bold);
        dashboardItem.Click += (_, _) => openDashboard();
        menu.Items.Add(dashboardItem);

        var reloadItem = new ToolStripMenuItem("Reload Config (profiles.json)");
        reloadItem.Click += (_, _) => _controller.ReloadConfig();
        menu.Items.Add(reloadItem);

        menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit Kexi");
        exitItem.Click += (_, _) => exitApp();
        menu.Items.Add(exitItem);

        _currentIcon = CreateStatusIcon(Color.FromArgb(46, 204, 113));
        _notifyIcon = new NotifyIcon
        {
            Icon = _currentIcon,
            Text = "Kexi Adaptive Keyboard & Taskbar",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => openDashboard();
        UpdateState(_controller.GetSnapshot());
    }

    public void UpdateState(RuntimeState state)
    {
        _adaptiveItem.Checked = state.AdaptiveEnabled;
        _adaptiveItem.Text = state.AdaptiveEnabled ? "Adaptive Mode: ON" : "Adaptive Mode: OFF";

        _bypassItem.Checked = state.EmergencyBypassActive;
        _bypassItem.Enabled = state.AdaptiveEnabled;
        _bypassItem.Text = state.EmergencyBypassActive ? "Emergency Bypass: ACTIVE" : "Emergency Bypass: OFF";

        _modeHeaderItem.Text = state.EmergencyBypassActive
            ? $"Kexi — BYPASS ({state.ActiveProfile.DisplayName})"
            : $"Kexi — {state.ActiveProfile.DisplayName}";

        _miniToggleItem.Checked = state.IsMiniToggleVisible;
        _hudItem.Checked = state.IsHudVisible;

        _autoOverrideItem.Checked = !state.ManualOverride.HasValue;
        foreach (var (activity, item) in _overrideItems)
        {
            item.Checked = state.ManualOverride == activity;
        }

        var statusColor = !state.AdaptiveEnabled
            ? Color.FromArgb(120, 130, 150)
            : state.EmergencyBypassActive
                ? Color.FromArgb(245, 158, 11)
                : ParseHexColor(state.ActiveProfile.AccentColor, Color.FromArgb(46, 204, 113));

        var nextIcon = CreateStatusIcon(statusColor);
        var previousIcon = _currentIcon;
        _currentIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        previousIcon?.Dispose();

        string tooltip = $"Kexi: {(state.AdaptiveEnabled ? "ON" : "OFF")} • {state.ActiveProfile.DisplayName}";
        if (state.EmergencyBypassActive)
        {
            tooltip += " (BYPASS)";
        }
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
    }

    private static Icon CreateStatusIcon(Color accent)
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new SolidBrush(Color.FromArgb(20, 24, 34));
        g.FillEllipse(bgBrush, 1, 1, 30, 30);

        using var ringPen = new Pen(accent, 3f);
        g.DrawEllipse(ringPen, 3, 3, 26, 26);

        using var font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(Color.White);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("K", font, textBrush, new RectangleF(0, 0, 32, 32), sf);

        var hIcon = bitmap.GetHicon();
        return (Icon)Icon.FromHandle(hIcon).Clone();
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        try
        {
            return ColorTranslator.FromHtml(hex);
        }
        catch
        {
            return fallback;
        }
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
