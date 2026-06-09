using Avalonia.Input;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using Sub2ApiWatcher.App.Platform.Windows;
using Sub2ApiWatcher.App.Refresh;
using Sub2ApiWatcher.App.ViewModels;
using Sub2ApiWatcher.App.Views;

namespace Sub2ApiWatcher.App.Services.Tray;

public sealed class WindowsTrayService : ITrayService
{
    private readonly UsageCache _usageCache;
    private readonly SummaryPopupViewModel _summaryViewModel;
    private readonly Func<DetailsWindow> _detailsWindowFactory;
    private readonly TrayMenuFactory _trayMenuFactory;
    private readonly TrayWindowPositioner _positioner;
    private WinFormsTrayIcon? _trayIcon;
    private DispatcherTimer? _summaryHideTimer;
    private DateTimeOffset _lastTrayHoverAt;
    private PixelPoint? _lastTrayHoverPosition;
    private bool _isPointerOverSummary;
    private SummaryPopupWindow? _summaryWindow;
    private DetailsWindow? _detailsWindow;

    public WindowsTrayService(
        UsageCache usageCache,
        SummaryPopupViewModel summaryViewModel,
        Func<DetailsWindow> detailsWindowFactory,
        TrayMenuFactory trayMenuFactory,
        TrayWindowPositioner positioner)
    {
        _usageCache = usageCache;
        _summaryViewModel = summaryViewModel;
        _detailsWindowFactory = detailsWindowFactory;
        _trayMenuFactory = trayMenuFactory;
        _positioner = positioner;
    }

    public void Initialize()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        _trayIcon = new WinFormsTrayIcon();
        _trayIcon.Hovered += OnTrayHovered;
        _trayIcon.LeftClicked += () => Dispatcher.UIThread.Post(OpenDetails);
        _trayIcon.ContextMenuOpening += () => Dispatcher.UIThread.Post(() => _summaryWindow?.Hide());
        _trayIcon.Initialize(iconPath,
        [
            new WinFormsTrayMenuItem("Refresh", () => Dispatcher.UIThread.Post(async () => await _trayMenuFactory.RefreshAsync())),
            new WinFormsTrayMenuItem("Open Details", () => Dispatcher.UIThread.Post(_trayMenuFactory.OpenDetails)),
            WinFormsTrayMenuItem.Separator,
            new WinFormsTrayMenuItem("Quit", () => Dispatcher.UIThread.Post(_trayMenuFactory.Quit))
        ]);
    }

    public void ShowSummary()
    {
        if (_summaryWindow is null)
        {
            _summaryWindow = new SummaryPopupWindow
            {
                DataContext = _summaryViewModel
            };
            _summaryWindow.PointerEntered += SummaryWindowOnPointerEntered;
            _summaryWindow.PointerExited += SummaryWindowOnPointerExited;
            _summaryWindow.PointerPressed += SummaryWindowOnPointerPressed;
        }

        var shouldPosition = !_summaryWindow.IsVisible;
        _summaryViewModel.RefreshFromCache();
        if (shouldPosition && _lastTrayHoverPosition is { } trayHoverPosition)
        {
            _positioner.PositionNearPoint(_summaryWindow, trayHoverPosition);
        }
        else if (shouldPosition)
        {
            _positioner.PositionNearTray(_summaryWindow);
        }

        _summaryWindow.Show();
        EnsureHideTimer();
    }

    public void OpenDetails()
    {
        var detailsWindow = GetOrCreateDetailsWindow();
        detailsWindow.Show();
        detailsWindow.Activate();
    }

    public DetailsWindow GetOrCreateDetailsWindow()
    {
        if (_detailsWindow is not null)
        {
            return _detailsWindow;
        }

        _detailsWindow = _detailsWindowFactory();
        _detailsWindow.Closed += (_, _) => _detailsWindow = null;
        return _detailsWindow;
    }

    private void SummaryWindowOnPointerExited(object? sender, PointerEventArgs e)
    {
        _isPointerOverSummary = false;
        _summaryWindow?.Hide();
    }

    private void SummaryWindowOnPointerEntered(object? sender, PointerEventArgs e)
    {
        _isPointerOverSummary = true;
    }

    private void SummaryWindowOnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsRefreshButtonEvent(e.Source))
        {
            return;
        }

        _summaryWindow?.Hide();
        OpenDetails();
    }

    private static bool IsRefreshButtonEvent(object? source)
    {
        for (var element = source as StyledElement; element is not null; element = element.Parent)
        {
            if (element.Name == "RefreshButton")
            {
                return true;
            }
        }

        return false;
    }

    private void OnTrayHovered(PixelPoint position)
    {
        _lastTrayHoverAt = DateTimeOffset.UtcNow;
        _lastTrayHoverPosition = position;
        Dispatcher.UIThread.Post(ShowSummary);
    }

    private void EnsureHideTimer()
    {
        if (_summaryHideTimer is not null)
        {
            return;
        }

        _summaryHideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _summaryHideTimer.Tick += (_, _) =>
        {
            if (_summaryWindow is not { IsVisible: true })
            {
                return;
            }

            if (!_isPointerOverSummary && DateTimeOffset.UtcNow - _lastTrayHoverAt > TimeSpan.FromMilliseconds(900))
            {
                _summaryWindow.Hide();
            }
        };
        _summaryHideTimer.Start();
    }

    public void Dispose()
    {
        _summaryHideTimer?.Stop();
        _trayIcon?.Dispose();
        _summaryWindow?.Close();
        _detailsWindow?.Close();
    }
}
