using System.Net;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class TuZiApiKeyQuotaUsageQueryTests
{
    [Fact]
    public async Task GetUsageAsync_RequestsQuotaWithBearerApiKeyAndMapsSubscriptionWindows()
    {
        var handler = new StubHttpMessageHandler("""
            {
                "code": 0,
                "message": "success",
                "data": {
                    "subscription": {
                        "daily_used": 2,
                        "daily_limit": 90,
                        "weekly_used": 30,
                        "weekly_limit": 450,
                        "monthly_used": 125.2259361,
                        "monthly_limit": 1800
                    }
                }
            }
            """);
        var query = new TuZiApiKeyQuotaUsageQuery(new HttpClient(handler));

        var progresses = await query.GetUsageAsync(
            Request("tuzi-key"),
            CancellationToken.None);

        Assert.Equal("https://api.tu-zi.com/reseller/v1/quota", handler.RequestUri?.ToString());
        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("tuzi-key", handler.AuthorizationParameter);
        Assert.Collection(
            progresses,
            progress =>
            {
                Assert.Equal("1d", progress.Label);
                Assert.Equal(2, progress.Used);
                Assert.Equal(90, progress.Limit);
            },
            progress =>
            {
                Assert.Equal("1w", progress.Label);
                Assert.Equal(30, progress.Used);
                Assert.Equal(450, progress.Limit);
            },
            progress =>
            {
                Assert.Equal("1m", progress.Label);
                Assert.Equal(125.2259361m, progress.Used);
                Assert.Equal(1800, progress.Limit);
            });
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsFailureWhenApiReturnsNonZeroCode()
    {
        var query = new TuZiApiKeyQuotaUsageQuery(new HttpClient(new StubHttpMessageHandler(
            """{ "code": 403, "message": "invalid key", "data": null }""")));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            query.GetUsageAsync(Request("tuzi-key"), CancellationToken.None));

        Assert.Contains("invalid key", exception.Message);
        Assert.DoesNotContain("tuzi-key", exception.Message);
    }

    private static ApiKeyQuotaUsageRequest Request(string apiKey)
        => new(
            new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active"),
            apiKey,
            new ApiKeyQuotaUsageAccountSettings("Direct", "tu-zi", new Dictionary<string, string>()),
            UsageStatsPeriod.Today);

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _content;

        public StubHttpMessageHandler(string content, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            _content = content;
            _statusCode = statusCode;
        }

        public Uri? RequestUri { get; private set; }

        public string? AuthorizationScheme { get; private set; }

        public string? AuthorizationParameter { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;

            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_content)
            });
        }
    }
}
