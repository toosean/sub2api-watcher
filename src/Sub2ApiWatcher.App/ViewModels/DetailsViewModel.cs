using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sub2ApiWatcher.App.Refresh;
using Sub2ApiWatcher.App.Services.Theme;
using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.ViewModels;

public sealed partial class DetailsViewModel : ObservableObject
{
    private readonly UsageCache _cache;
    private readonly UsageRefreshService _refreshService;
    private readonly ConfigPaths _configPaths;
    private readonly ISettingsStore _settingsStore;
    private readonly AppThemeService _themeService;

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
    private string lastRefresh = "Never";

    [ObservableProperty]
    private string? lastError;

    [ObservableProperty]
    private bool isRefreshing;

    [ObservableProperty]
    private bool isSummaryLoading;

    [ObservableProperty]
    private double summaryValueOpacity = 1;

    [ObservableProperty]
    private ThemeOption selectedThemeOption;

    [ObservableProperty]
    private string currentThemeLabel = "System";

    [ObservableProperty]
    private UsageRangeOption selectedUsageRange = UsageRangeOption.All;

    [ObservableProperty]
    private GridLength accountColumnWidth = new(160);

    [ObservableProperty]
    private GridLength platformColumnWidth = new(120);

    [ObservableProperty]
    private GridLength typeColumnWidth = new(120);

    [ObservableProperty]
    private GridLength costColumnWidth = new(82);

    [ObservableProperty]
    private GridLength tokensColumnWidth = new(82);

    [ObservableProperty]
    private GridLength requestsColumnWidth = new(92);

    [ObservableProperty]
    private GridLength statusColumnWidth = new(92);

    public DetailsViewModel(
        UsageCache cache,
        UsageRefreshService refreshService,
        ConfigPaths configPaths,
        ISettingsStore settingsStore,
        AppThemeService themeService)
    {
        _cache = cache;
        _refreshService = refreshService;
        _configPaths = configPaths;
        _settingsStore = settingsStore;
        _themeService = themeService;
        selectedThemeOption = ThemeOptions.First(option => option.Mode == _themeService.CurrentMode);
        currentThemeLabel = selectedThemeOption.Label;
        _themeService.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppThemeService.CurrentMode))
            {
                SelectedThemeOption = ThemeOptions.First(option => option.Mode == _themeService.CurrentMode);
                CurrentThemeLabel = SelectedThemeOption.Label;
                RefreshFromCache();
            }
        };
        _cache.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshFromCache);
        RefreshFromCache();
    }

    public ObservableCollection<AccountUsageRow> Accounts { get; } = [];

    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new(AppThemeMode.System, "System"),
        new(AppThemeMode.Light, "Light"),
        new(AppThemeMode.Dark, "Dark")
    ];

    public IReadOnlyList<UsageRangeOption> UsageRangeOptions { get; } =
    [
        UsageRangeOption.All,
        UsageRangeOption.Month,
        UsageRangeOption.Today
    ];

    public string SettingsFilePath => _configPaths.SettingsFile;

    public string ConfigDirectoryPath => _configPaths.ConfigDirectory;

    [RelayCommand]
    public async Task RefreshAsync()
    {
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
        TotalCost = Formatters.MoneyAmount(summary.TotalCost);
        TotalTokens = Formatters.Tokens(summary.TotalTokens);
        TotalRequests = Formatters.Count(summary.TotalRequests);
        ProgressValue = (double)(summary.OverallProgress?.Percentage ?? 0);
        ProgressPercent = Formatters.Percent(summary.OverallProgress?.Percentage ?? 0);
        LastRefresh = summary.LastRefreshedAt is null ? "Never" : $"{summary.LastRefreshedAt.Value.ToLocalTime():HH:mm}";
        LastError = _cache.LastError;
        IsSummaryLoading = _cache.IsSummaryLoading;
        SummaryValueOpacity = IsSummaryLoading ? 0.52 : 1;

        Accounts.Clear();
        foreach (var row in _cache.Snapshots.Select(snapshot => AccountUsageRow.FromSnapshot(snapshot, IsDarkTheme())))
        {
            Accounts.Add(row);
        }
    }

    public void OpenConfigFile()
    {
        OpenPath(SettingsFilePath);
    }

    public void OpenConfigFolder()
    {
        OpenPath(ConfigDirectoryPath);
    }

    [RelayCommand]
    public async Task OpenSub2ApiAsync()
    {
        try
        {
            var settings = await _settingsStore.LoadAsync(CancellationToken.None);
            OpenPath(settings.Sub2Api.BaseUrl.ToString());
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
    }

    [RelayCommand]
    public async Task CycleThemeAsync()
    {
        var nextMode = _themeService.CurrentMode switch
        {
            AppThemeMode.System => AppThemeMode.Light,
            AppThemeMode.Light => AppThemeMode.Dark,
            _ => AppThemeMode.System
        };

        await _themeService.SetThemeModeAsync(nextMode, CancellationToken.None);
    }

    partial void OnSelectedThemeOptionChanged(ThemeOption value)
    {
        CurrentThemeLabel = value.Label;
        _ = _themeService.SetThemeModeAsync(value.Mode, CancellationToken.None);
    }

    partial void OnSelectedUsageRangeChanged(UsageRangeOption value)
    {
        _cache.SelectPeriod(value.Period);
        _ = RefreshAsync();
    }

    private static void OpenPath(string path)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }

    private bool IsDarkTheme()
        => _themeService.CurrentMode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => Avalonia.Application.Current?.ActualThemeVariant == ThemeVariant.Dark
        };

}

public sealed record ThemeOption(AppThemeMode Mode, string Label);

public sealed record UsageRangeOption(UsageStatsPeriod Period, string Key, string Label)
{
    public static UsageRangeOption All { get; } = new(UsageStatsPeriod.All, "all", "All");

    public static UsageRangeOption Month { get; } = new(UsageStatsPeriod.Month, "month", "Month");

    public static UsageRangeOption Today { get; } = new(UsageStatsPeriod.Today, "today", "Today");
}

public sealed record AccountUsageRow(
    string StateBrush,
    string Account,
    string Platform,
    string Type,
    string Cost,
    string Tokens,
    string Requests,
    IReadOnlyList<AccountProgressRow> ProgressRows,
    string Status,
    string StatusForeground,
    string StatusBackground,
    string StatusBorder)
{
    public static AccountUsageRow FromSnapshot(UsageSnapshot snapshot, bool isDarkTheme)
    {
        var statusClass = snapshot.Status switch
        {
            "OK" => "ok",
            "Warning" => "warning",
            "Attention" => "attention",
            "Error" => "error",
            "Loading" => "loading",
            _ => "neutral"
        };

        var brush = statusClass switch
        {
            "ok" => "#31d16b",
            "warning" => "#ffbd38",
            "attention" => "#3498ff",
            "error" => "#ff5757",
            "loading" => "#3b82f6",
            _ => "#8b949e"
        };
        var progressRows = BuildProgressRows(snapshot, brush);

        return new AccountUsageRow(
            brush,
            snapshot.Account.Name,
            FormatAccountPlatform(snapshot.Account.Platform),
            FormatAccountType(snapshot.Account.Type),
            Formatters.Money(snapshot.Cost),
            Formatters.Tokens(snapshot.Tokens),
            Formatters.Count(snapshot.Requests),
            progressRows,
            snapshot.Status,
            StatusColorFor(statusClass, isDarkTheme, "foreground"),
            StatusColorFor(statusClass, isDarkTheme, "background"),
            StatusColorFor(statusClass, isDarkTheme, "border"));
    }

    private static string FormatAccountPlatform(string? platform)
        => Normalize(platform) switch
        {
            "" => "Unknown",
            "openai" => "OpenAI",
            _ => platform?.Trim() ?? "Unknown"
        };

    private static string FormatAccountType(string? type)
        => Normalize(type) switch
        {
            "" => "Unknown",
            "apikey" => "API Key",
            "oauth" => "OAuth",
            _ => type?.Trim() ?? "Unknown"
        };

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .ToLowerInvariant();

    private static IReadOnlyList<AccountProgressRow> BuildProgressRows(UsageSnapshot snapshot, string brush)
    {
        var progresses = snapshot.Progresses is { Count: > 0 }
            ? snapshot.Progresses
            : snapshot.Progress is null
                ? []
                : [snapshot.Progress];

        return progresses
            .Select(progress => new AccountProgressRow(
                progress.Label ?? string.Empty,
                (double)progress.Percentage,
                Formatters.Percent(progress.Percentage),
                brush))
            .ToList();
    }

    private static string StatusColorFor(string statusClass, bool isDarkTheme, string part)
        => (statusClass, isDarkTheme, part) switch
        {
            ("ok", false, "foreground") => "#15803d",
            ("ok", false, "background") => "#ecfdf3",
            ("ok", false, "border") => "#86efac",
            ("warning", false, "foreground") => "#b45309",
            ("warning", false, "background") => "#fffbeb",
            ("warning", false, "border") => "#fcd34d",
            ("attention", false, "foreground") => "#1d4ed8",
            ("attention", false, "background") => "#eff6ff",
            ("attention", false, "border") => "#93c5fd",
            ("loading", false, "foreground") => "#1d4ed8",
            ("loading", false, "background") => "#eff6ff",
            ("loading", false, "border") => "#93c5fd",
            ("error", false, "foreground") => "#b91c1c",
            ("error", false, "background") => "#fef2f2",
            ("error", false, "border") => "#fca5a5",
            (_, false, "foreground") => "#475569",
            (_, false, "background") => "#f8fafc",
            (_, false, "border") => "#cbd5e1",
            ("ok", true, "foreground") => "#76e08e",
            ("ok", true, "background") => "#173f28",
            ("ok", true, "border") => "#2f8f55",
            ("warning", true, "foreground") => "#ffce5c",
            ("warning", true, "background") => "#3a2e11",
            ("warning", true, "border") => "#9f7220",
            ("attention", true, "foreground") => "#55a7ff",
            ("attention", true, "background") => "#142f4b",
            ("attention", true, "border") => "#2f72ad",
            ("loading", true, "foreground") => "#55a7ff",
            ("loading", true, "background") => "#142f4b",
            ("loading", true, "border") => "#2f72ad",
            ("error", true, "foreground") => "#ff8f8f",
            ("error", true, "background") => "#3a1717",
            ("error", true, "border") => "#9b3838",
            (_, true, "foreground") => "#a8b3bd",
            (_, true, "background") => "#20282d",
            (_, true, "border") => "#3a444b",
            _ => "#8b949e"
        };
}

public sealed record AccountProgressRow(
    string Label,
    double ProgressValue,
    string ProgressPercent,
    string Brush);
