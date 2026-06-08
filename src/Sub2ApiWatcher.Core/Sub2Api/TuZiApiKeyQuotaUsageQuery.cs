using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed class TuZiApiKeyQuotaUsageQuery : IApiKeyQuotaUsageQuery
{
    private static readonly Uri QuotaUri = new("https://api.tu-zi.com/reseller/v1/quota");
    private readonly HttpClient _httpClient;

    public TuZiApiKeyQuotaUsageQuery(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public string Provider => "tu-zi";

    public async Task<IReadOnlyList<UsageProgress>> GetUsageAsync(
        ApiKeyQuotaUsageRequest request,
        CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, QuotaUri);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Tu-Zi quota request failed with HTTP {(int)response.StatusCode} ({response.StatusCode}).");
        }

        var payload = await response.Content.ReadFromJsonAsync<TuZiQuotaResponse>(cancellationToken);
        if (payload is null)
        {
            throw new InvalidOperationException("Tu-Zi quota response was empty.");
        }

        if (payload.Code != 0)
        {
            throw new InvalidOperationException($"Tu-Zi returned code {payload.Code}: {payload.Message}");
        }

        var subscription = payload.Data?.Subscription
            ?? throw new InvalidOperationException("Tu-Zi quota response did not include subscription data.");

        return
        [
            Progress("1d", subscription.DailyUsed, subscription.DailyLimit),
            Progress("1w", subscription.WeeklyUsed, subscription.WeeklyLimit),
            Progress("1m", subscription.MonthlyUsed, subscription.MonthlyLimit)
        ];
    }

    private static UsageProgress Progress(string label, decimal used, decimal limit)
        => new(
            used,
            limit,
            "%",
            UsageProgressKind.SubscriptionQuota,
            UsagePeriod.None,
            label);

    private sealed record TuZiQuotaResponse(
        [property: JsonPropertyName("code")] int Code,
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("data")] TuZiQuotaData? Data);

    private sealed record TuZiQuotaData(
        [property: JsonPropertyName("subscription")] TuZiSubscriptionQuota? Subscription);

    private sealed record TuZiSubscriptionQuota(
        [property: JsonPropertyName("daily_used")] decimal DailyUsed,
        [property: JsonPropertyName("daily_limit")] decimal DailyLimit,
        [property: JsonPropertyName("weekly_used")] decimal WeeklyUsed,
        [property: JsonPropertyName("weekly_limit")] decimal WeeklyLimit,
        [property: JsonPropertyName("monthly_used")] decimal MonthlyUsed,
        [property: JsonPropertyName("monthly_limit")] decimal MonthlyLimit);
}
