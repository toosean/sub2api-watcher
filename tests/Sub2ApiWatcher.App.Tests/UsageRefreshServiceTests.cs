using System.Net;
using Sub2ApiWatcher.App.Refresh;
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
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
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
        Assert.Equal(7.0m, finishedSnapshot.Cost);
        Assert.Equal(10.00m, cache.Summary.TotalCost);
        Assert.Equal(1_000_000, cache.Summary.TotalTokens);
        Assert.Equal(100, cache.Summary.TotalRequests);

        cache.SelectPeriod(UsageStatsPeriod.Month);
        Assert.Equal(5.00m, cache.Summary.TotalCost);

        cache.SelectPeriod(UsageStatsPeriod.Today);
        var popup = new SummaryPopupViewModel(cache);
        Assert.Equal("$2.50", popup.TotalCost);
        Assert.Equal("250K", popup.TotalTokens);
        Assert.Equal("25", popup.TotalRequests);
    }

    [Fact]
    public async Task RefreshAsync_PreservesPreviousSnapshotWhenAccountUsageFails()
    {
        var cache = new UsageCache();
        var service = new UsageRefreshService(
            new StaticSettingsStore(Settings()),
            CreateUsageService(
                [
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                Response(HttpMethod.Get, UsageUrl(25), """{ "code": 500, "message": "failed", "data": null }""")
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(7.0m, snapshot.Cost);
        Assert.Equal(7_600_000, snapshot.Tokens);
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
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), """{ "code": 401, "message": "bad key", "data": null }""")
                ]),
            new UsageAggregator(),
            cache);

        await service.RefreshAsync(CancellationToken.None);
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(7.0m, snapshot.Cost);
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
                .. StatsResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
                Response(HttpMethod.Get, UsageUrl(25), UsageJson()),
                .. StatsErrorResponses(),
                Response(HttpMethod.Get, AccountsUrl(), AccountsJson()),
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

    private static Sub2ApiSettings Settings()
        => new(new Uri("https://sub2api.example"), "admin-key", "Asia/Hong_Kong", 20, "five_hour");

    private static Sub2ApiUsageService CreateUsageService(params StubResponse[] responses)
        => new(new HttpClient(new StubHttpMessageHandler(responses)));

    private static string AccountsUrl()
        => "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=20&platform=&type=&status=active&privacy_mode=&group=&search=&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong";

    private static string UsageUrl(long accountId)
        => $"https://sub2api.example/api/v1/admin/accounts/{accountId}/usage?timezone=Asia%2FHong_Kong";

    private static StubResponse[] StatsResponses()
    {
        var today = CurrentHongKongDate();
        return
        [
            Response(HttpMethod.Get, StatsUrl(new DateOnly(1970, 1, 1), today), StatsJson(100, 1_000_000, 10.00m)),
            Response(HttpMethod.Get, StatsUrl(new DateOnly(today.Year, today.Month, 1), today), StatsJson(50, 500_000, 5.00m)),
            Response(HttpMethod.Get, StatsUrl(today, today), StatsJson(25, 250_000, 2.50m))
        ];
    }

    private static StubResponse[] StatsErrorResponses()
    {
        var today = CurrentHongKongDate();
        return
        [
            Response(HttpMethod.Get, StatsUrl(new DateOnly(1970, 1, 1), today), """{ "code": 500, "message": "stats failed", "data": null }"""),
            Response(HttpMethod.Get, StatsUrl(new DateOnly(today.Year, today.Month, 1), today), """{ "code": 500, "message": "stats failed", "data": null }"""),
            Response(HttpMethod.Get, StatsUrl(today, today), """{ "code": 500, "message": "stats failed", "data": null }""")
        ];
    }

    private static DateOnly CurrentHongKongDate()
        => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date);

    private static string StatsUrl(DateOnly startDate, DateOnly endDate)
        => $"https://sub2api.example/api/v1/admin/usage/stats?start_date={startDate:yyyy-MM-dd}&end_date={endDate:yyyy-MM-dd}&timezone=Asia%2FHong_Kong";

    private static string AccountsJson()
        => """
           {
             "code": 0,
             "message": "success",
             "data": {
               "items": [
                 { "id": 25, "name": "Plus", "platform": "openai", "type": "oauth", "status": "active" }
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
