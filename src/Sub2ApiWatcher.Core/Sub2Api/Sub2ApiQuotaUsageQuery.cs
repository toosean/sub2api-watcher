using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed class Sub2ApiQuotaUsageQuery : IApiKeyQuotaUsageQuery
{
    private readonly HttpClient _httpClient;

    public Sub2ApiQuotaUsageQuery(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public string Provider => "sub2api";

    public async Task<IReadOnlyList<UsageProgress>> GetUsageAsync(
        ApiKeyQuotaUsageRequest request,
        CancellationToken cancellationToken)
    {
        var baseUrl = RequiredOption(request.Settings, "baseUrl");
        var email = RequiredOption(request.Settings, "email");
        var password = RequiredOption(request.Settings, "password");
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
        {
            throw new InvalidOperationException("Sub2API quota option 'baseUrl' must be an absolute URL.");
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, "/api/v1/auth/login"))
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Sub2API quota login failed with HTTP {(int)response.StatusCode} ({response.StatusCode}).");
        }

        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken);
        if (payload is null)
        {
            throw new InvalidOperationException("Sub2API quota login response was empty.");
        }

        if (payload.Code != 0)
        {
            throw new InvalidOperationException($"Sub2API quota login returned code {payload.Code}: {payload.Message}");
        }

        var user = payload.Data?.User
            ?? throw new InvalidOperationException("Sub2API quota login response did not include user data.");
        var limit = user.TotalRecharged <= 0 ? 0 : user.TotalRecharged;
        var used = limit <= 0 ? 0 : Math.Max(limit - user.Balance, 0);

        return
        [
            new UsageProgress(
                used,
                limit,
                "%",
                UsageProgressKind.CreditBalance,
                UsagePeriod.None,
                "bal")
        ];
    }

    private static string RequiredOption(ApiKeyQuotaUsageAccountSettings settings, string name)
    {
        if (!settings.Options.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Sub2API quota option '{name}' is required.");
        }

        return value;
    }

    private sealed record LoginRequest(
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("password")] string Password);

    private sealed record LoginResponse(
        [property: JsonPropertyName("code")] int Code,
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("data")] LoginData? Data);

    private sealed record LoginData(
        [property: JsonPropertyName("user")] LoginUser? User);

    private sealed record LoginUser(
        [property: JsonPropertyName("balance")] decimal Balance,
        [property: JsonPropertyName("total_recharged")] decimal TotalRecharged);
}
