using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Threading;
using Sub2ApiWatcher.App.Refresh;

namespace Sub2ApiWatcher.App.ViewModels;

public sealed partial class SummaryPopupViewModel : ObservableObject
{
    private readonly UsageCache _cache;
    private readonly UsageRefreshService _refreshService;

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

    [ObservableProperty]
    private bool isRefreshing;

    [ObservableProperty]
    private bool isSummaryLoading;

    [ObservableProperty]
    private string refreshLabel = "Refresh";

    [ObservableProperty]
    private double summaryValueOpacity = 1;

    public SummaryPopupViewModel(UsageCache cache, UsageRefreshService refreshService)
    {
        _cache = cache;
        _refreshService = refreshService;
        _cache.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshFromCache);
        RefreshFromCache();
    }

    public bool IsLoading => IsRefreshing || IsSummaryLoading;

    public bool CanRefresh => !IsLoading;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        if (!CanRefresh)
        {
            return;
        }

        IsRefreshing = true;
        try
        {
            await _refreshService.RefreshAsync(CancellationToken.None);
        }
        finally
        {
            IsRefreshing = false;
        }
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
        IsSummaryLoading = _cache.IsSummaryLoading;
        SummaryValueOpacity = IsLoading ? 0.56 : 1;
    }

    partial void OnIsRefreshingChanged(bool value)
        => UpdateLoadingState();

    partial void OnIsSummaryLoadingChanged(bool value)
        => UpdateLoadingState();

    private void UpdateLoadingState()
    {
        RefreshLabel = IsLoading ? "Refreshing" : "Refresh";
        SummaryValueOpacity = IsLoading ? 0.56 : 1;
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(CanRefresh));
        RefreshCommand.NotifyCanExecuteChanged();
    }
}
