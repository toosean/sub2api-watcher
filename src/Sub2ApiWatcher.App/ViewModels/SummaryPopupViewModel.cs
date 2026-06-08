using CommunityToolkit.Mvvm.ComponentModel;
using Avalonia.Threading;
using Sub2ApiWatcher.App.Refresh;

namespace Sub2ApiWatcher.App.ViewModels;

public sealed partial class SummaryPopupViewModel : ObservableObject
{
    private readonly UsageCache _cache;

    [ObservableProperty]
    private string totalCost = "$0.00";

    [ObservableProperty]
    private string totalTokens = "0";

    [ObservableProperty]
    private string totalRequests = "0";

    [ObservableProperty]
    private string progressPercent = "0%";

    [ObservableProperty]
    private double progressValue;

    [ObservableProperty]
    private string progressText = "No quota data";

    [ObservableProperty]
    private string lastRefresh = "Never";

    [ObservableProperty]
    private bool hasError;

    public SummaryPopupViewModel(UsageCache cache)
    {
        _cache = cache;
        _cache.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshFromCache);
        RefreshFromCache();
    }

    public void RefreshFromCache()
    {
        var summary = _cache.Summary;
        TotalCost = Formatters.Money(summary.TotalCost);
        TotalTokens = Formatters.Tokens(summary.TotalTokens);
        TotalRequests = Formatters.Count(summary.TotalRequests);
        ProgressPercent = Formatters.Percent(summary.OverallProgress?.Percentage ?? 0);
        ProgressValue = (double)(summary.OverallProgress?.Percentage ?? 0);
        ProgressText = Formatters.ProgressText(summary.OverallProgress);
        LastRefresh = Formatters.LastRefresh(summary.LastRefreshedAt);
        HasError = _cache.LastError is not null || summary.FailedAccountCount > 0;
    }
}
