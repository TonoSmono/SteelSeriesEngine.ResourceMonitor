using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using SteelSeriesEngine.ResourceMonitor.Core.Localization;
using Forms = System.Windows.Forms;

namespace SteelSeriesEngine.ResourceMonitor.App.Services;

public sealed class TrayIconService : IDisposable
{
    private const string AppDisplayName = "SteelSeriesEngine.ResourceMonitor";

    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripItem _openItem;
    private readonly Forms.ToolStripMenuItem _pauseItem;
    private readonly Forms.ToolStripItem _nextItem;
    private readonly Forms.ToolStripItem _previousItem;
    private readonly Forms.ToolStripItem _exitItem;
    private readonly Icon _icon;
    private bool _isPaused;
    private bool _disposed;

    public event Action? ShowWindowRequested;
    public event Action? TogglePauseRequested;
    public event Action? NextScreenRequested;
    public event Action? PreviousScreenRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _icon = LoadAppIcon();

        var menu = new Forms.ContextMenuStrip();
        _openItem = menu.Items.Add(string.Empty, null, (_, _) => ShowWindowRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());

        _pauseItem = new Forms.ToolStripMenuItem(string.Empty, null, (_, _) => TogglePauseRequested?.Invoke());
        menu.Items.Add(_pauseItem);
        _nextItem = menu.Items.Add(string.Empty, null, (_, _) => NextScreenRequested?.Invoke());
        _previousItem = menu.Items.Add(string.Empty, null, (_, _) => PreviousScreenRequested?.Invoke());

        menu.Items.Add(new Forms.ToolStripSeparator());
        _exitItem = menu.Items.Add(string.Empty, null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = AppDisplayName,
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowWindowRequested?.Invoke();

        ApplyLanguage();
        Localizer.Current.LanguageChanged += ApplyLanguage;
    }

    private void ApplyLanguage()
    {
        var strings = Localizer.Current;
        _openItem.Text = strings.Format("Tray_Open", AppDisplayName);
        _pauseItem.Text = strings[_isPaused ? "Tray_Resume" : "Tray_Pause"];
        _nextItem.Text = strings["Tray_Next"];
        _previousItem.Text = strings["Tray_Previous"];
        _exitItem.Text = strings["Tray_Exit"];
    }

    public void UpdateState(bool isPaused, string? activeScreenName)
    {
        if (_disposed) return;

        _isPaused = isPaused;
        _pauseItem.Text = Localizer.Current[isPaused ? "Tray_Resume" : "Tray_Pause"];

        string tooltip = string.IsNullOrWhiteSpace(activeScreenName)
            ? AppDisplayName
            : $"ResourceMonitor: {activeScreenName}";
        if (tooltip.Length > 63)
            tooltip = tooltip[..63];

        _notifyIcon.Text = tooltip;
    }

    public void ShowBalloon(string title, string message)
    {
        if (_disposed) return;
        _notifyIcon.ShowBalloonTip(2500, title, message, Forms.ToolTipIcon.Info);
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/app-icon.ico", UriKind.Absolute);
            var resourceInfo = Application.GetResourceStream(uri);
            if (resourceInfo?.Stream is not null)
            {
                using var stream = resourceInfo.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // Fall back to programmatically drawn icon
        }

        return CreateFallbackIcon();
    }

    private static Icon CreateFallbackIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(18, 22, 30));

        using var borderPen = new Pen(Color.FromArgb(255, 90, 31), 2.5f);
        g.DrawRectangle(borderPen, 2, 4, 27, 23);

        using var whiteBrush = new SolidBrush(Color.White);
        g.FillRectangle(whiteBrush, 6, 17, 4, 7);
        g.FillRectangle(whiteBrush, 12, 12, 4, 12);
        g.FillRectangle(whiteBrush, 18, 15, 4, 9);
        g.FillRectangle(whiteBrush, 24, 9, 3, 15);

        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Localizer.Current.LanguageChanged -= ApplyLanguage;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
