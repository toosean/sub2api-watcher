using Avalonia.Controls;
using Sub2ApiWatcher.App.Refresh;

namespace Sub2ApiWatcher.App.Services.Tray;

public sealed class TrayMenuFactory
{
    private readonly UsageRefreshService _refreshService;
    private readonly Action _openDetails;
    private readonly Action _quit;

    public TrayMenuFactory(
        UsageRefreshService refreshService,
        Action openDetails,
        Action quit)
    {
        _refreshService = refreshService;
        _openDetails = openDetails;
        _quit = quit;
    }

    public NativeMenu Create()
    {
        var menu = new NativeMenu();
        menu.Items.Add(Item("Refresh", RefreshAsync));
        menu.Items.Add(Item("Open Details", OpenDetails));
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(Item("Quit", Quit));
        return menu;
    }

    public Task RefreshAsync()
        => _refreshService.RefreshAsync(CancellationToken.None);

    public void OpenDetails()
        => _openDetails();

    public void Quit()
        => _quit();

    private static NativeMenuItem Item(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => action();
        return item;
    }

    private static NativeMenuItem Item(string header, Func<Task> action)
    {
        var item = new NativeMenuItem(header);
        item.Click += async (_, _) => await action();
        return item;
    }

}
