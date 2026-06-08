using Avalonia;
using Avalonia.Controls;

namespace Sub2ApiWatcher.App.Platform.Windows;

public sealed class TrayWindowPositioner
{
    public void PositionNearIcon(Window window, PixelRect iconRect)
    {
        var screen = window.Screens.ScreenFromPoint(iconRect.Center) ?? window.Screens.Primary;
        if (screen is null)
        {
            return;
        }

        var workingArea = screen.WorkingArea;
        var windowSize = GetWindowPixelSize(window, screen.Scaling);
        var x = iconRect.Center.X - windowSize.Width / 2;
        var y = iconRect.Y - windowSize.Height - 10;

        if (y < workingArea.Y)
        {
            y = workingArea.Y + 8;
        }

        x = Math.Clamp(x, workingArea.X + 8, workingArea.Right - windowSize.Width - 8);
        y = Math.Clamp(y, workingArea.Y + 8, workingArea.Bottom - windowSize.Height - 8);
        window.Position = new PixelPoint(x, y);
    }

    public void PositionNearPoint(Window window, PixelPoint point)
    {
        var screen = window.Screens.ScreenFromPoint(point) ?? window.Screens.Primary;
        if (screen is null)
        {
            return;
        }

        var workingArea = screen.WorkingArea;
        var windowSize = GetWindowPixelSize(window, screen.Scaling);
        var x = point.X - windowSize.Width / 2;
        var y = point.Y - windowSize.Height - 18;

        if (y < workingArea.Y)
        {
            y = point.Y + 18;
        }

        x = Math.Clamp(x, workingArea.X + 8, workingArea.Right - windowSize.Width - 8);
        y = Math.Clamp(y, workingArea.Y + 8, workingArea.Bottom - windowSize.Height - 8);
        window.Position = new PixelPoint(x, y);
    }

    public void PositionNearTray(Window window)
    {
        var screen = window.Screens.Primary;
        if (screen is null)
        {
            return;
        }

        var workingArea = screen.WorkingArea;
        var windowSize = GetWindowPixelSize(window, screen.Scaling);
        var x = workingArea.Right - windowSize.Width - 28;
        var y = workingArea.Bottom - windowSize.Height - 18;
        window.Position = new PixelPoint(Math.Max(workingArea.X, x), Math.Max(workingArea.Y, y));
    }

    private static (int Width, int Height) GetWindowPixelSize(Window window, double scaling)
    {
        var width = double.IsFinite(window.Width) && window.Width > 0 ? window.Width : window.Bounds.Width;
        var height = double.IsFinite(window.Height) && window.Height > 0 ? window.Height : window.Bounds.Height;

        return (
            Math.Max(1, (int)Math.Ceiling(width * scaling)),
            Math.Max(1, (int)Math.Ceiling(height * scaling)));
    }
}
