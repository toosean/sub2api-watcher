using System.Net;
using System.Text.Json;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class Sub2ApiQuotaUsageQueryTests
{
    [Fact]
    public async Task GetUsageAsync_PostsLoginAndMapsSpentBalanceQuota()
    {
        var handler = new StubHttpMessageHandler("""
            {
                "code": 0,
                "message": "success",
                "data": {
                    "access_token": "access-secret",
                    "refresh_token": "refresh-secret",
                    "expires_in": 86400,
                    "token_type": "Bearer",
                    "user": {
                        "balance": 7.00998634,
                        "total_recharged": 10
                    }
                }
            }
            """);
        var query = new Sub2ApiQuotaUsageQuery(new HttpClient(handler));

        var progresses = await query.GetUsageAsync(Request(), CancellationToken.None);

        Assert.Equal("https://sub2api.example/api/v1/auth/login", handler.RequestUri?.ToString());
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.NotNull(handler.Body);
        using var document = JsonDocument.Parse(handler.Body);
        Assert.Equal("user@example.com", document.RootElement.GetProperty("email").GetString());
        Assert.Equal("login-password", document.RootElement.GetProperty("password").GetString());

        var progress = Assert.Single(progresses);
        Assert.Equal("bal", progress.Label);
        Assert.Equal(10, progress.Limit);
        Assert.Equal(2.99001366m, progress.Used);
        Assert.Equal(UsageProgressKind.CreditBalance, progress.Kind);
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsZeroProgressWhenTotalRechargedIsZero()
    {
        var query = new Sub2ApiQuotaUsageQuery(new HttpClient(new StubHttpMessageHandler("""
            {
                "code": 0,
                "message": "success",
                "data": {
                    "user": {
                        "balance": 7,
                        "total_recharged": 0
                    }
                }
            }
            """)));

        var progress = Assert.Single(await query.GetUsageAsync(Request(), CancellationToken.None));

        Assert.Equal(0, progress.Used);
        Assert.Equal(0, progress.Limit);
    }

    [Fact]
    public async Task GetUsageAsync_RequiresLoginOptions()
    {
        var query = new Sub2ApiQuotaUsageQuery(new HttpClient(new StubHttpMessageHandler("{}")));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            query.GetUsageAsync(
                Request(options: new Dictionary<string, string>
                {
                    ["baseUrl"] = "https://sub2api.example",
                    ["email"] = "user@example.com"
                }),
                CancellationToken.None));

        Assert.Contains("password", exception.Message);
        Assert.DoesNotContain("user@example.com", exception.Message);
    }

    [Fact]
    public async Task GetUsageAsync_ReturnsFailureWithoutLeakingSecrets()
    {
        var query = new Sub2ApiQuotaUsageQuery(new HttpClient(new StubHttpMessageHandler("""
            {
                "code": 401,
                "message": "invalid credentials",
                "data": {
                    "access_token": "access-secret",
                    "refresh_token": "refresh-secret"
                }
            }
            """)));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            query.GetUsageAsync(Request(), CancellationToken.None));

        Assert.Contains("invalid credentials", exception.Message);
        Assert.DoesNotContain("login-password", exception.Message);
        Assert.DoesNotContain("access-secret", exception.Message);
        Assert.DoesNotContain("refresh-secret", exception.Message);
    }

    private static ApiKeyQuotaUsageRequest Request(IReadOnlyDictionary<string, string>? options = null)
        => new(
            new Sub2ApiAccount(27, "Direct", "openai", "apikey", "active"),
            "unused-api-key",
            new ApiKeyQuotaUsageAccountSettings(
                "Direct",
                "sub2api",
                options ?? new Dictionary<string, string>
                {
                    ["baseUrl"] = "https://sub2api.example",
                    ["email"] = "user@example.com",
                    ["password"] = "login-password"
                }),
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

        public HttpMethod? Method { get; private set; }

        public Uri? RequestUri { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            Body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_content)
            };
        }
    }
}
