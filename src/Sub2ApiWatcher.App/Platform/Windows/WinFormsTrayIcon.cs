using Avalonia;
using System.Drawing;
using Forms = System.Windows.Forms;

namespace Sub2ApiWatcher.App.Platform.Windows;

public sealed class WinFormsTrayIcon : IDisposable
{
    private readonly Forms.ContextMenuStrip _contextMenu = new();
    private readonly Forms.NotifyIcon _notifyIcon = new();
    private Icon? _icon;

    public event Action<PixelPoint>? Hovered;

    public event Action? LeftClicked;

    public event Action? ContextMenuOpening;

    public void Initialize(string iconPath, IReadOnlyList<WinFormsTrayMenuItem> items)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The tray service is only available on Windows.");
        }

        _icon = File.Exists(iconPath) ? new Icon(iconPath) : (Icon)SystemIcons.Application.Clone();
        BuildContextMenu(items);

        _notifyIcon.Icon = _icon;
        _notifyIcon.Text = "Sub2API Watcher";
        _notifyIcon.ContextMenuStrip = _contextMenu;
        _notifyIcon.Visible = true;
        _notifyIcon.MouseMove += (_, _) =>
        {
            var position = Forms.Control.MousePosition;
            Hovered?.Invoke(new PixelPoint(position.X, position.Y));
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                LeftClicked?.Invoke();
            }
        };
    }

    private void BuildContextMenu(IReadOnlyList<WinFormsTrayMenuItem> items)
    {
        _contextMenu.Items.Clear();

        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                _contextMenu.Items.Add(new Forms.ToolStripSeparator());
                continue;
            }

            var menuItem = new Forms.ToolStripMenuItem(item.Text);
            menuItem.Click += (_, _) => item.Action();
            _contextMenu.Items.Add(menuItem);
        }

        _contextMenu.Opening += (_, _) => ContextMenuOpening?.Invoke();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _icon?.Dispose();
    }
}

public sealed record WinFormsTrayMenuItem(string Text, Action Action, bool IsSeparator = false)
{
    public static WinFormsTrayMenuItem Separator { get; } = new(string.Empty, static () => { }, true);
}
