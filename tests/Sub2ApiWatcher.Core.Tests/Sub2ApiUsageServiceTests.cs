using System.Net;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class Sub2ApiUsageServiceTests
{
    [Fact]
    public async Task GetActiveAccountsAsync_LoadsAllPagesAndFiltersSchedulableAccounts()
    {
        var service = CreateService(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=2&platform=&type=&status=&privacy_mode=&group=&search=&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 25, "name": "Plus", "platform": "openai", "type": "oauth", "status": "active", "schedulable": true },
                      { "id": 26, "name": "Hidden", "platform": "openai", "type": "oauth", "status": "active", "schedulable": false }
                    ],
                    "pages": 2
                  }
                }
                """),
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=2&page_size=2&platform=&type=&status=&privacy_mode=&group=&search=&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 27, "name": "Direct", "platform": "openai", "type": "apikey", "status": "paused", "schedulable": true }
                    ],
                    "pages": 2
                  }
                }
                """));

        var accounts = await service.GetActiveAccountsAsync(Settings(pageSize: 2), CancellationToken.None);

        Assert.Collection(
            accounts,
            account =>
            {
                Assert.Equal(25, account.Id);
                Assert.Equal("Plus", account.Name);
                Assert.Equal("oauth", account.Type);
            },
            account =>
            {
                Assert.Equal(27, account.Id);
                Assert.Equal("Direct", account.Name);
                Assert.Equal("apikey", account.Type);
            });
    }

    [Fact]
    public async Task GetActiveAccountRecordsAsync_MapsCredentialsApiKey()
    {
        var service = CreateService(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=20&platform=&type=&status=&privacy_mode=&group=&search=&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      {
                        "id": 27,
                        "name": "Direct",
                        "platform": "openai",
                        "type": "apikey",
                        "status": "active",
                        "schedulable": true,
                        "credentials": { "api_key": "account-key" }
                      }
                    ],
                    "pages": 1
                  }
                }
                """));

        var records = await service.GetActiveAccountRecordsAsync(Settings(), CancellationToken.None);

        var record = Assert.Single(records);
        Assert.Equal("Direct", record.Account.Name);
        Assert.Equal("account-key", record.ApiKey);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_MapsDirectAndSubscriptionUsage()
    {
        var service = CreateService(
            StatsResponse("2026-06-08", "2026-06-08", 25, 76, 6_300_000, 7.21m),
            StatsResponse("2026-06-08", "2026-06-08", 27, 46, 2_100_000, 2.65m),
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts/25/usage?timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "updated_at": "2026-06-08T01:00:00Z",
                    "five_hour": {
                      "utilization": 35,
                      "resets_at": "2026-06-08T05:00:00Z",
                      "window_stats": { "requests": 80, "tokens": 7600000, "cost": 7.0 }
                    },
                    "seven_day": {
                      "utilization": 99,
                      "resets_at": "2026-06-11T01:00:00Z",
                      "window_stats": { "requests": 688, "tokens": 62400000, "cost": 71.09 }
                    }
                  }
                }
                """));
        var accounts = new[]
        {
            new Sub2ApiAccount(25, "Plus", "openai", "oauth", "active"),
            new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active")
        };
        var updates = new List<long>();

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(),
            accounts,
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            snapshot => updates.Add(snapshot.Account.Id),
            CancellationToken.None);

        var plus = snapshots.Single(snapshot => snapshot.Account.Id == 25);
        Assert.Equal(7.21m, plus.Cost);
        Assert.Equal(6_300_000, plus.Tokens);
        Assert.Equal(76, plus.Requests);
        Assert.Equal("5h", plus.Progress?.Label);
        Assert.Equal(35, plus.Progress?.Used);
        Assert.Equal(DateTimeOffset.Parse("2026-06-08T01:00:00Z"), plus.RefreshedAt);
        Assert.Collection(
            plus.Progresses ?? [],
            progress => Assert.Equal("5h", progress.Label),
            progress => Assert.Equal("7d", progress.Label));

        var direct = snapshots.Single(snapshot => snapshot.Account.Id == 27);
        Assert.Equal(2.65m, direct.Cost);
        Assert.Equal(2_100_000, direct.Tokens);
        Assert.Equal(46, direct.Requests);
        Assert.Null(direct.Progress);
        Assert.Equal("OK", direct.Status);
        Assert.Contains(25, updates);
        Assert.Contains(27, updates);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_FallsBackToSevenDayWhenFiveHourMissing()
    {
        var service = CreateService(
            StatsResponse("2026-06-08", "2026-06-08", 25, 688, 62_400_000, 71.09m),
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts/25/usage?timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "seven_day": {
                      "utilization": 80,
                      "resets_at": "2026-06-11T01:00:00Z",
                      "window_stats": { "requests": 688, "tokens": 62400000, "cost": 71.09 }
                    }
                  }
                }
                """));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(),
            [new Sub2ApiAccount(25, "Plus", "openai", "oauth", "active")],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.True(snapshot.IsSuccess, snapshot.ErrorMessage);
        Assert.Equal("7d", snapshot.Progress?.Label);
        Assert.Equal("Attention", snapshot.Status);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_UsesConfiguredApiKeyQuotaUsageForMatchingAccountName()
    {
        var quotaQuery = new FakeApiKeyQuotaUsageQuery(
            "openai",
            [new UsageProgress(40, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "API Key")]);
        var service = CreateService(
            [quotaQuery],
            StatsResponse("2026-06-08", "2026-06-08", 27, 46, 2_100_000, 2.65m));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(apiKeyQuotaUsage: new ApiKeyQuotaUsageSettings([
                new ApiKeyQuotaUsageAccountSettings(
                    " Direct ",
                    "openai",
                    new Dictionary<string, string> { ["model"] = "quota" })
            ])),
            [new Sub2ApiAccountRecord(new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active"), "account-key")],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.Equal(2.65m, snapshot.Cost);
        Assert.Equal("OK", snapshot.Status);
        Assert.Equal(40, snapshot.Progress?.Used);
        Assert.Equal(100, snapshot.Progress?.Limit);
        Assert.Equal("API Key", snapshot.Progress?.Label);
        Assert.Same(snapshot.Progress, Assert.Single(snapshot.Progresses ?? []));
        Assert.Equal("Direct", quotaQuery.Request?.Account.Name);
        Assert.Equal("account-key", quotaQuery.Request?.ApiKey);
        Assert.Equal(UsageStatsPeriod.Today, quotaQuery.Request?.Period);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_DoesNotUseApiKeyQuotaUsageWhenAccountNameDoesNotMatch()
    {
        var quotaQuery = new FakeApiKeyQuotaUsageQuery(
            "openai",
            [new UsageProgress(40, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "API Key")]);
        var service = CreateService(
            [quotaQuery],
            StatsResponse("2026-06-08", "2026-06-08", 27, 46, 2_100_000, 2.65m));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(apiKeyQuotaUsage: new ApiKeyQuotaUsageSettings([
                new ApiKeyQuotaUsageAccountSettings("Other", "openai", new Dictionary<string, string>())
            ])),
            [new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active")],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.Null(snapshot.Progress);
        Assert.Equal("OK", snapshot.Status);
        Assert.Null(quotaQuery.Request);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_ReturnsErrorWhenConfiguredApiKeyQuotaProviderIsNotImplemented()
    {
        var service = CreateService(
            StatsResponse("2026-06-08", "2026-06-08", 27, 46, 2_100_000, 2.65m));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(apiKeyQuotaUsage: new ApiKeyQuotaUsageSettings([
                new ApiKeyQuotaUsageAccountSettings("Direct", "openai", new Dictionary<string, string>())
            ])),
            [new Sub2ApiAccountRecord(new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active"), "account-key")],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.Equal(2.65m, snapshot.Cost);
        Assert.Equal(2_100_000, snapshot.Tokens);
        Assert.Equal(46, snapshot.Requests);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("not implemented", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_ReturnsErrorWhenConfiguredApiKeyQuotaAccountHasNoCredentialsApiKey()
    {
        var quotaQuery = new FakeApiKeyQuotaUsageQuery(
            "openai",
            [new UsageProgress(40, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "API Key")]);
        var service = CreateService(
            [quotaQuery],
            StatsResponse("2026-06-08", "2026-06-08", 27, 46, 2_100_000, 2.65m));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(apiKeyQuotaUsage: new ApiKeyQuotaUsageSettings([
                new ApiKeyQuotaUsageAccountSettings("Direct", "openai", new Dictionary<string, string>())
            ])),
            [new Sub2ApiAccountRecord(new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active"), null)],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.Equal(2.65m, snapshot.Cost);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("credentials.api_key", snapshot.ErrorMessage);
        Assert.DoesNotContain("account-key", snapshot.ErrorMessage);
        Assert.Null(quotaQuery.Request);
    }

    [Fact]
    public async Task GetUsageSnapshotsAsync_ReturnsErrorForUnsupportedAccount()
    {
        var service = CreateService(
            StatsResponse("2026-06-08", "2026-06-08", 99, 1, 2, 3m));

        var snapshots = await service.GetUsageSnapshotsAsync(
            Settings(),
            [new Sub2ApiAccount(99, "Unsupported", "anthropic", "token", "active")],
            UsageStatsPeriod.Today,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            null,
            CancellationToken.None);

        var snapshot = Assert.Single(snapshots);
        Assert.False(snapshot.IsSuccess);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("not supported", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task GetUsageStatsAsync_RequestsDateRangeAndMapsTotals()
    {
        var service = CreateService(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/usage/stats?start_date=2026-06-08&end_date=2026-06-08&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "total_requests": 528,
                    "total_tokens": 55178242,
                    "total_cost": 56.56611565
                  }
                }
                """));

        var stats = await service.GetUsageStatsAsync(
            Settings(),
            UsageStatsPeriod.Today,
            null,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            CancellationToken.None);

        Assert.Equal(UsageStatsPeriod.Today, stats.Period);
        Assert.Equal(56.56611565m, stats.TotalCost);
        Assert.Equal(55_178_242, stats.TotalTokens);
        Assert.Equal(528, stats.TotalRequests);
    }

    [Fact]
    public async Task GetUsageStatsAsync_IncludesAccountIdWhenProvided()
    {
        var service = CreateService(
            StatsResponse("2026-06-08", "2026-06-08", 25, 76, 6_300_000, 7.21m));

        var stats = await service.GetUsageStatsAsync(
            Settings(),
            UsageStatsPeriod.Today,
            25,
            DateTimeOffset.Parse("2026-06-08T01:00:00Z"),
            CancellationToken.None);

        Assert.Equal(7.21m, stats.TotalCost);
        Assert.Equal(6_300_000, stats.TotalTokens);
        Assert.Equal(76, stats.TotalRequests);
    }

    [Fact]
    public void GetUsageStatsDateRange_UsesCurrentDateInConfiguredTimezone()
    {
        var utcNow = DateTimeOffset.Parse("2026-06-07T18:30:00Z");

        Assert.Equal(
            new UsageStatsDateRange(new DateOnly(1970, 1, 1), new DateOnly(2026, 6, 8)),
            Sub2ApiUsageService.GetUsageStatsDateRange(UsageStatsPeriod.All, "Asia/Hong_Kong", utcNow));
        Assert.Equal(
            new UsageStatsDateRange(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 8)),
            Sub2ApiUsageService.GetUsageStatsDateRange(UsageStatsPeriod.Month, "Asia/Hong_Kong", utcNow));
        Assert.Equal(
            new UsageStatsDateRange(new DateOnly(2026, 6, 8), new DateOnly(2026, 6, 8)),
            Sub2ApiUsageService.GetUsageStatsDateRange(UsageStatsPeriod.Today, "Asia/Hong_Kong", utcNow));
    }

    [Fact]
    public async Task GetActiveAccountsAsync_ReturnsFailureForMissingApiKey()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.GetActiveAccountsAsync(Settings(adminApiKey: ""), CancellationToken.None));

        Assert.Contains("admin API key", exception.Message);
    }

    private static Sub2ApiSettings Settings(
        string adminApiKey = "admin-key",
        int pageSize = 20,
        ApiKeyQuotaUsageSettings? apiKeyQuotaUsage = null)
        => new(
            new Uri("https://sub2api.example"),
            adminApiKey,
            "Asia/Hong_Kong",
            pageSize,
            "five_hour",
            apiKeyQuotaUsage ?? ApiKeyQuotaUsageSettings.Empty);

    private static Sub2ApiUsageService CreateService(params (HttpMethod Method, string Url, string Content)[] responses)
    {
        var handler = new StubHttpMessageHandler(responses);
        return new Sub2ApiUsageService(new HttpClient(handler));
    }

    private static Sub2ApiUsageService CreateService(
        IEnumerable<IApiKeyQuotaUsageQuery> quotaQueries,
        params (HttpMethod Method, string Url, string Content)[] responses)
    {
        var handler = new StubHttpMessageHandler(responses);
        return new Sub2ApiUsageService(new HttpClient(handler), quotaQueries);
    }

    private static (HttpMethod Method, string Url, string Content) StatsResponse(
        string startDate,
        string endDate,
        long accountId,
        long requests,
        long tokens,
        decimal cost)
        => (HttpMethod.Get,
            $"https://sub2api.example/api/v1/admin/usage/stats?start_date={startDate}&end_date={endDate}&account_id={accountId}&timezone=Asia%2FHong_Kong",
            StatsJson(requests, tokens, cost));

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

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly List<(HttpMethod Method, string Url, string Content)> _responses;

        public StubHttpMessageHandler(IEnumerable<(HttpMethod Method, string Url, string Content)> responses)
        {
            _responses = responses.ToList();
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = _responses.FirstOrDefault(item =>
                item.Method == request.Method
                && item.Url == request.RequestUri?.ToString());
            Assert.NotEqual(default, response);
            _responses.Remove(response);
            Assert.True(request.Headers.Contains("x-api-key"));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response.Content)
            });
        }
    }

    private sealed class FakeApiKeyQuotaUsageQuery : IApiKeyQuotaUsageQuery
    {
        private readonly IReadOnlyList<UsageProgress> _progresses;

        public FakeApiKeyQuotaUsageQuery(string provider, IReadOnlyList<UsageProgress> progresses)
        {
            Provider = provider;
            _progresses = progresses;
        }

        public string Provider { get; }

        public ApiKeyQuotaUsageRequest? Request { get; private set; }

        public Task<IReadOnlyList<UsageProgress>> GetUsageAsync(
            ApiKeyQuotaUsageRequest request,
            CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(_progresses);
        }
    }
}

