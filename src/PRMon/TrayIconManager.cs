using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using PRMon.Services;
using Application = System.Windows.Application;

namespace PRMon;

/// <summary>
/// Manages the system tray icon with context menu (Open, Pause/Resume, Exit).
/// </summary>
public class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private readonly MonitorViewModel _viewModel;
    private readonly ToolStripMenuItem _pauseItem;

    public TrayIconManager(Window mainWindow, MonitorViewModel viewModel)
    {
        _mainWindow = mainWindow;
        _viewModel = viewModel;

        _pauseItem = new ToolStripMenuItem("Pause Monitoring", null, OnPauseResumeClick);

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Open Dashboard", null, OnOpenClick);
        contextMenu.Items.Add(_pauseItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Exit", null, OnExitClick);

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "PR Monitor",
            Visible = true,
            ContextMenuStrip = contextMenu
        };

        _notifyIcon.DoubleClick += OnOpenClick;

        // Minimize to tray when the window is closed
        _mainWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            _mainWindow.Hide();
        };
    }

    private void OnOpenClick(object? sender, EventArgs e)
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Maximized;
        _mainWindow.Activate();
    }

    private void OnPauseResumeClick(object? sender, EventArgs e)
    {
        _viewModel.IsPaused = !_viewModel.IsPaused;
        _pauseItem.Text = _viewModel.IsPaused ? "Resume Monitoring" : "Pause Monitoring";
        _notifyIcon.Text = _viewModel.IsPaused ? "PR Monitor (Paused)" : "PR Monitor";
    }

    private void OnExitClick(object? sender, EventArgs e)
    {
        _notifyIcon.Visible = false;
        Dispose();
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
