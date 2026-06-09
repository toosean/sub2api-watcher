using System.Net;
using Sub2ApiWatcher.App.Refresh;
using Sub2ApiWatcher.App.Services.Theme;
using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.App.ViewModels;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Tests;

public sealed class UsageRefreshServiceTests
{
    [Fact]
    public async Task RefreshAsync_PublishesLoadingSnapshotsBeforeUsageCompletes()
    {
        var usageResponse = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                DeferredResponse(HttpMethod.Get, UsageUrl(25), usageResponse)
                ]),
            new UsageAggregator(),
            cache);

        var refreshTask = service.RefreshAsync(CancellationToken.None);
        await WaitUntilAsync(() => cache.Snapshots.Count == 1 && cache.Snapshots[0].Status == "Loading");

        usageResponse.SetResult(UsageJson());
        await refreshTask.WaitAsync(TimeSpan.FromSeconds(2));

        var finishedSnapshot = Assert.Single(cache.Snapshots);
        Assert.Equal("OK", finishedSnapshot.Status);
        Assert.Equal(7.21m, finishedSnapshot.Cost);
        Assert.Equal(6_300_000, finishedSnapshot.Tokens);
        Assert.Equal(76, finishedSnapshot.Requests);
        Assert.Equal(10.00m, cache.Summary.TotalCost);
        Assert.Equal(1_000_000, cache.Summary.TotalTokens);
        Assert.Equal(100, cache.Summary.TotalRequests);
    }

    [Fact]
    public async Task RefreshAsync_PreservesPreviousSnapshotWhenAccountUsageFails()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), """{ "code": 500, "message": "failed", "data": null }""")
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(7.21m, snapshot.Cost);
        Assert.Equal(6_300_000, snapshot.Tokens);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("failed", snapshot.ErrorMessage);
        Assert.Equal(1, cache.Summary.FailedAccountCount);
        Assert.Contains("Plus", cache.LastError);
    }

    [Fact]
    public async Task RefreshAsync_PreservesCacheWhenAccountsRequestFails()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), """{ "code": 401, "message": "bad key", "data": null }""")
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(7.21m, snapshot.Cost);
        Assert.Equal("OK", snapshot.Status);
        Assert.Contains("bad key", cache.LastError);
    }

    [Fact]
    public async Task RefreshAsync_PreservesPreviousStatsWhenStatsRequestFails()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                GlobalStatsErrorResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson())
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        Assert.Equal(10.00m, cache.Summary.TotalCost);
        Assert.Equal(1_000_000, cache.Summary.TotalTokens);
        Assert.Contains("All", cache.LastError);
    }

    [Fact]
    public async Task RefreshAsync_PreservesPreviousRowStatsWhenAccountStatsFails()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsErrorResponse(25)
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(7.21m, snapshot.Cost);
        Assert.Equal(6_300_000, snapshot.Tokens);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("stats failed", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task RefreshAsync_ExposesSummaryLoadingAndPreservesPreviousSummary()
    {
        var globalStatsResponse = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                DeferredResponse(HttpMethod.Get, StatsUrl(CurrentPeriodStartDate(), CurrentHongKongDate()), globalStatsResponse),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson())
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        var refreshTask = service.RefreshAsync(CancellationToken.None);

        await WaitUntilAsync(() => cache.IsSummaryLoading);
        Assert.Equal(10.00m, cache.Summary.TotalCost);

        globalStatsResponse.SetResult(StatsJson(110, 1_100_000, 11.00m));
        await refreshTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.False(cache.IsSummaryLoading);
        Assert.Equal(11.00m, cache.Summary.TotalCost);
    }

    [Fact]
    public async Task DetailsViewModel_RefreshesImmediatelyWhenUsageRangeChanges()
    {
        var cache = new UsageCache();
        var settingsStore = new StaticSettingsStore(Settings());
        var service = new UsageRefreshService(
            settingsStore,
            CreateUsageService(
                [
                GlobalStatsResponse(UsageStatsPeriod.Today, 25, 250_000, 2.50m),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25, UsageStatsPeriod.Today, 25, 250_000, 2.50m),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson())
                ]),
            new UsageAggregator(),
            cache);
        var viewModel = new DetailsViewModel(
            cache,
            service,
            new ConfigPaths(),
            settingsStore,
            new AppThemeService(settingsStore));

        viewModel.SelectedUsageRange = UsageRangeOption.Today;

        await WaitUntilAsync(() => cache.Summary.TotalCost == 2.50m);
        Assert.Equal(UsageStatsPeriod.Today, cache.SelectedPeriod);
    }

    [Fact]
    public async Task SummaryPopupViewModel_RefreshCommand_TracksRefreshLoadingState()
    {
        var usageResponse = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                GlobalStatsResponse(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                AccountStatsResponse(25),
                DeferredResponse(HttpMethod.Get, UsageUrl(25), usageResponse)
                ]),
            new UsageAggregator(),
            cache);
        var viewModel = new SummaryPopupViewModel(cache, service);

        var refreshTask = viewModel.RefreshCommand.ExecuteAsync(null);

        await WaitUntilAsync(() => viewModel.IsRefreshing && viewModel.IsLoading && !viewModel.CanRefresh);
        Assert.Equal("Refreshing", viewModel.RefreshLabel);
        Assert.Equal(0.56, viewModel.SummaryValueOpacity);

        usageResponse.SetResult(UsageJson());
        await refreshTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.False(viewModel.IsRefreshing);
        Assert.False(viewModel.IsLoading);
        Assert.True(viewModel.CanRefresh);
        Assert.Equal("Refresh", viewModel.RefreshLabel);
        Assert.Equal(1, viewModel.SummaryValueOpacity);
    }

    [Fact]
    public void SummaryPopupViewModel_RefreshFromCache_TracksSummaryLoadingState()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(),
            new UsageAggregator(),
            cache);
        var viewModel = new SummaryPopupViewModel(cache, service);

        cache.Update(
            UsageStatsPeriod.All,
            [],
            new UsageSummary(1.25m, 2500, 3, null, 0, 0, null),
            isSummaryLoading: true,
            lastError: null);
        viewModel.RefreshFromCache();

        Assert.True(viewModel.IsSummaryLoading);
        Assert.True(viewModel.IsLoading);
        Assert.False(viewModel.CanRefresh);
        Assert.Equal("Refreshing", viewModel.RefreshLabel);
        Assert.Equal(0.56, viewModel.SummaryValueOpacity);
    }

    private static Sub2ApiSettings Settings()
        => new(new Uri("https://sub2api.example"), "admin-key", "Asia/Hong_Kong", 20, "five_hour");

    private static Sub2ApiUsageService CreateUsageService(params StubResponse[] responses)
        => new(new HttpClient(new StubHttpMessageHandler(responses)));

    private static string AccountsUrl()
        => "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=20&platform=&type=&status=&privacy_mode=&group=&search=&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong";

    private static string UsageUrl(long accountId)
        => $"https://sub2api.example/api/v1/admin/accounts/{accountId}/usage?timezone=Asia%2FHong_Kong";

    private static StubResponse GlobalStatsResponse(
        UsageStatsPeriod period = UsageStatsPeriod.All,
        long requests = 100,
        long tokens = 1_000_000,
        decimal cost = 10.00m)
        => Response(HttpMethod.Get, StatsUrl(StartDate(period), CurrentHongKongDate()), StatsJson(requests, tokens, cost));

    private static StubResponse GlobalStatsErrorResponse(UsageStatsPeriod period = UsageStatsPeriod.All)
        => Response(HttpMethod.Get, StatsUrl(StartDate(period), CurrentHongKongDate()), """{ "code": 500, "message": "stats failed", "data": null }""");

    private static StubResponse AccountStatsResponse(
        long accountId,
        UsageStatsPeriod period = UsageStatsPeriod.All,
        long requests = 76,
        long tokens = 6_300_000,
        decimal cost = 7.21m)
        => Response(HttpMethod.Get, StatsUrl(StartDate(period), CurrentHongKongDate(), accountId), StatsJson(requests, tokens, cost));

    private static StubResponse AccountStatsErrorResponse(long accountId, UsageStatsPeriod period = UsageStatsPeriod.All)
        => Response(HttpMethod.Get, StatsUrl(StartDate(period), CurrentHongKongDate(), accountId), """{ "code": 500, "message": "stats failed", "data": null }""");

    private static DateOnly CurrentHongKongDate()
        => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date);

    private static DateOnly CurrentPeriodStartDate()
        => StartDate(UsageStatsPeriod.All);

    private static DateOnly StartDate(UsageStatsPeriod period)
    {
        var today = CurrentHongKongDate();
        return period switch
        {
            UsageStatsPeriod.Today => today,
            UsageStatsPeriod.Month => new DateOnly(today.Year, today.Month, 1),
            _ => new DateOnly(1970, 1, 1)
        };
    }

    private static string StatsUrl(DateOnly startDate, DateOnly endDate, long? accountId = null)
        => $"https://sub2api.example/api/v1/admin/usage/stats?start_date={startDate:yyyy-MM-dd}&end_date={endDate:yyyy-MM-dd}"
            + (accountId is null ? string.Empty : $"&account_id={accountId.Value}")
            + "&timezone=Asia%2FHong_Kong";

    private static string AccountsJson()
        => """
           {
             "code": 0,
             "message": "success",
             "data": {
               "items": [
                 { "id": 25, "name": "Plus", "platform": "openai", "type": "oauth", "status": "active", "schedulable": true }
               ],
               "pages": 1
             }
           }
           """;

    private static string UsageJson()
        => """
           {
             "code": 0,
             "message": "success",
             "data": {
               "updated_at": "2026-06-08T01:00:00Z",
               "five_hour": {
                 "utilization": 35,
                 "resets_at": "2026-06-08T05:00:00Z",
                 "window_stats": { "requests": 80, "tokens": 7600000, "cost": 7.0 }
               }
             }
           }
           """;

    private static string StatsJson(long requests, long tokens, decimal cost)
        => $$"""
           {
             "code": 0,
             "message": "success",
             "data": {
               "total_requests": {{requests}},
               "total_tokens": {{tokens}},
               "total_cost": {{cost}}
             }
           }
           """;

    private static StubResponse Response(HttpMethod method, string url, string content)
        => new(method, url, Task.FromResult(content));

    private static StubResponse DeferredResponse(HttpMethod method, string url, TaskCompletionSource<string> content)
        => new(method, url, content.Task);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class StaticSettingsStore : ISettingsStore
    {
        private AppSettings _settings;

        public StaticSettingsStore(Sub2ApiSettings sub2ApiSettings)
        {
            _settings = new AppSettings(AppThemeMode.System, sub2ApiSettings, 5);
        }

        public Task<AppSettings> LoadAsync(CancellationToken cancellationToken)
            => Task.FromResult(_settings);

        public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
        {
            _settings = settings;
            return Task.CompletedTask;
        }
    }

    private sealed record StubResponse(HttpMethod Method, string Url, Task<string> Content);

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly List<StubResponse> _responses;

        public StubHttpMessageHandler(IEnumerable<StubResponse> responses)
        {
            _responses = responses.ToList();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = _responses.FirstOrDefault(item =>
                item.Method == request.Method
                && item.Url == request.RequestUri?.ToString());
            Assert.NotNull(response);
            _responses.Remove(response);
            Assert.True(request.Headers.Contains("x-api-key"));

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(await response.Content.WaitAsync(cancellationToken))
            };
        }
    }
}

