using System.Net;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Providers;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class Sub2ApiUsageProviderTests
{
    [Fact]
    public async Task GetUsageAsync_MapsDirectBillingStats()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=https%3A%2F%2Fwww.apikey.fun&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 27, "name": "https://www.apikey.fun", "platform": "openai", "type": "apikey", "status": "active" }
                    ]
                  }
                }
                """),
            (HttpMethod.Post, "https://sub2api.example/api/v1/admin/accounts/today-stats/batch",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "stats": {
                      "27": { "requests": 46, "tokens": 2100000, "cost": 2.65, "user_cost": 9.99 }
                    }
                  }
                }
                """));

        var snapshot = await provider.GetUsageAsync(Account("https://www.apikey.fun"), CancellationToken.None);

        Assert.True(snapshot.IsSuccess);
        Assert.Equal(2.65m, snapshot.Cost);
        Assert.Equal(2_100_000, snapshot.Tokens);
        Assert.Equal(46, snapshot.Requests);
        Assert.Null(snapshot.Progress);
        Assert.Null(snapshot.Progresses);
        Assert.Equal("OK", snapshot.Status);
    }

    [Fact]
    public async Task GetUsageAsync_MapsSubscriptionFiveHourWindow()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=Lethanhcon.gquoc01%40gmail.com&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 25, "name": "Lethanhcon.gquoc01@gmail.com", "platform": "openai", "type": "oauth", "status": "active" }
                    ]
                  }
                }
                """),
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
                      "window_stats": { "requests": 80, "tokens": 7600000, "cost": 7.0, "user_cost": 99.0 }
                    },
                    "seven_day": {
                      "utilization": 99,
                      "resets_at": "2026-06-11T01:00:00Z",
                      "window_stats": { "requests": 688, "tokens": 62400000, "cost": 71.09 }
                    }
                  }
                }
                """));

        var snapshot = await provider.GetUsageAsync(Account("Lethanhcon.gquoc01@gmail.com"), CancellationToken.None);

        Assert.True(snapshot.IsSuccess);
        Assert.Equal(7.0m, snapshot.Cost);
        Assert.Equal(7_600_000, snapshot.Tokens);
        Assert.Equal(80, snapshot.Requests);
        Assert.Equal(35, snapshot.Progress?.Used);
        Assert.Equal(100, snapshot.Progress?.Limit);
        Assert.Equal("%", snapshot.Progress?.Unit);
        Assert.Equal("5h", snapshot.Progress?.Label);
        Assert.Collection(
            snapshot.Progresses ?? [],
            progress =>
            {
                Assert.Equal("5h", progress.Label);
                Assert.Equal(35, progress.Used);
            },
            progress =>
            {
                Assert.Equal("7d", progress.Label);
                Assert.Equal(99, progress.Used);
            });
        Assert.Equal("OK", snapshot.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-06-08T01:00:00Z"), snapshot.RefreshedAt);
    }

    [Fact]
    public async Task GetUsageAsync_FallsBackToSevenDayWhenFiveHourMissing()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=OpenAI Plus&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 25, "name": "OpenAI Plus", "platform": "openai", "type": "oauth", "status": "active" }
                    ]
                  }
                }
                """),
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

        var snapshot = await provider.GetUsageAsync(Account("OpenAI Plus"), CancellationToken.None);

        Assert.True(snapshot.IsSuccess, snapshot.ErrorMessage);
        Assert.Equal(71.09m, snapshot.Cost);
        Assert.Equal(62_400_000, snapshot.Tokens);
        Assert.Equal(688, snapshot.Requests);
        Assert.Equal("7d", snapshot.Progress?.Label);
        var progress = Assert.Single(snapshot.Progresses ?? []);
        Assert.Equal("7d", progress.Label);
        Assert.Equal(80, progress.Used);
        Assert.Equal("Attention", snapshot.Status);
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsFailureWhenNameMissing()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=missing&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": { "items": [] }
                }
                """));

        var snapshot = await provider.GetUsageAsync(Account("missing"), CancellationToken.None);

        Assert.False(snapshot.IsSuccess);
        Assert.Equal("Error", snapshot.Status);
        Assert.Contains("was not found", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsFailureWhenNameIsDuplicated()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=dup&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                {
                  "code": 0,
                  "message": "success",
                  "data": {
                    "items": [
                      { "id": 1, "name": "dup", "platform": "openai", "type": "apikey", "status": "active" },
                      { "id": 2, "name": "dup", "platform": "openai", "type": "apikey", "status": "active" }
                    ]
                  }
                }
                """));

        var snapshot = await provider.GetUsageAsync(Account("dup"), CancellationToken.None);

        Assert.False(snapshot.IsSuccess);
        Assert.Contains("is not unique", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsFailureForApiErrorCode()
    {
        var provider = CreateProvider(
            (HttpMethod.Get, "https://sub2api.example/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group=&search=anything&sort_by=schedulable&sort_order=desc&timezone=Asia%2FHong_Kong",
                """
                { "code": 401, "message": "Authorization required", "data": null }
                """));

        var snapshot = await provider.GetUsageAsync(Account("anything"), CancellationToken.None);

        Assert.False(snapshot.IsSuccess);
        Assert.Contains("code 401", snapshot.ErrorMessage);
    }

    private static ApiAccount Account(string accountName)
        => new(
            "local-id",
            accountName,
            "sub2api",
            new AccountSecret("admin-key"),
            true,
            new Dictionary<string, string>
            {
                ["baseUrl"] = "https://sub2api.example",
                ["accountName"] = accountName,
                ["timezone"] = "Asia/Hong_Kong",
                ["usageMode"] = "auto",
                ["window"] = "five_hour"
            });

    private static Sub2ApiUsageProvider CreateProvider(params (HttpMethod Method, string Url, string Content)[] responses)
    {
        var handler = new StubHttpMessageHandler(responses);
        return new Sub2ApiUsageProvider(new HttpClient(handler));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpMethod Method, string Url, string Content)> _responses;

        public StubHttpMessageHandler(IEnumerable<(HttpMethod Method, string Url, string Content)> responses)
        {
            _responses = new Queue<(HttpMethod Method, string Url, string Content)>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.True(_responses.TryDequeue(out var response), $"Unexpected request: {request.Method} {request.RequestUri}");
            Assert.Equal(response.Method, request.Method);
            Assert.Equal(response.Url, request.RequestUri?.ToString());
            Assert.True(request.Headers.Contains("x-api-key"));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response.Content)
            });
        }
    }
}
