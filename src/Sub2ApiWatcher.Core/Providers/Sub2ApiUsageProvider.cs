using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Providers;

public sealed class Sub2ApiUsageProvider : IUsageProvider
{
    private const string DefaultTimezone = "Asia/Hong_Kong";
    private const string DefaultUsageMode = "auto";
    private const string DefaultWindow = "five_hour";

    private readonly HttpClient _httpClient;

    public Sub2ApiUsageProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public string Id => "sub2api";

    public async Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        try
        {
            var options = Sub2ApiOptions.FromAccount(account);
            var remoteAccount = await GetMatchingAccountAsync(options, account.Secret.ApiKey, cancellationToken);
            var mode = ResolveUsageMode(options.UsageMode, remoteAccount);

            return mode switch
            {
                Sub2ApiUsageMode.Direct => await GetDirectUsageAsync(account, options, remoteAccount, cancellationToken),
                Sub2ApiUsageMode.Subscription => await GetSubscriptionUsageAsync(account, options, remoteAccount, cancellationToken),
                _ => throw new InvalidOperationException($"Unsupported Sub2API usage mode '{options.UsageMode}'.")
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Failure(account, ex.Message);
        }
    }

    private async Task<Sub2ApiAccountItem> GetMatchingAccountAsync(
        Sub2ApiOptions options,
        string apiKey,
        CancellationToken cancellationToken)
    {
        var request = CreateRequest(HttpMethod.Get, options, BuildAccountsPath(options), apiKey);
        var response = await SendAsync<Sub2ApiResponse<Sub2ApiAccountsPage>>(request, cancellationToken);
        var items = response.Data?.Items ?? [];
        var matches = items
            .Where(item => string.Equals(item.Name, options.AccountName, StringComparison.Ordinal))
            .ToList();

        return matches.Count switch
        {
            1 => matches[0],
            0 => throw new InvalidOperationException($"Sub2API account named '{options.AccountName}' was not found."),
            _ => throw new InvalidOperationException($"Sub2API account name '{options.AccountName}' is not unique.")
        };
    }

    private async Task<UsageSnapshot> GetDirectUsageAsync(
        ApiAccount account,
        Sub2ApiOptions options,
        Sub2ApiAccountItem remoteAccount,
        CancellationToken cancellationToken)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            options,
            "/api/v1/admin/accounts/today-stats/batch",
            account.Secret.ApiKey);
        request.Content = JsonContent.Create(new Sub2ApiTodayStatsRequest([remoteAccount.Id]));

        var response = await SendAsync<Sub2ApiResponse<Sub2ApiTodayStatsData>>(request, cancellationToken);
        var statsKey = remoteAccount.Id.ToString();
        if (response.Data?.Stats is null || !response.Data.Stats.TryGetValue(statsKey, out var stats))
        {
            throw new InvalidOperationException($"Sub2API today stats did not include account '{remoteAccount.Name}'.");
        }

        return new UsageSnapshot(
            account,
            stats.Cost,
            stats.Tokens,
            stats.Requests,
            null,
            DateTimeOffset.UtcNow,
            StatusFromAccount(remoteAccount));
    }

    private async Task<UsageSnapshot> GetSubscriptionUsageAsync(
        ApiAccount account,
        Sub2ApiOptions options,
        Sub2ApiAccountItem remoteAccount,
        CancellationToken cancellationToken)
    {
        var request = CreateRequest(
            HttpMethod.Get,
            options,
            $"/api/v1/admin/accounts/{remoteAccount.Id}/usage?timezone={Uri.EscapeDataString(options.Timezone)}",
            account.Secret.ApiKey);
        var response = await SendAsync<Sub2ApiResponse<Sub2ApiUsageData>>(request, cancellationToken);
        var data = response.Data ?? throw new InvalidOperationException("Sub2API usage response did not include data.");
        var selected = SelectUsageWindow(data, options.Window);
        var stats = selected.WindowStats
            ?? throw new InvalidOperationException($"Sub2API usage window '{selected.Name}' did not include window stats.");

        var refreshedAt = data.UpdatedAt ?? DateTimeOffset.UtcNow;
        var progress = new UsageProgress(
            selected.Utilization,
            100,
            "%",
            UsageProgressKind.SubscriptionQuota,
            UsagePeriod.None,
            LabelForWindow(selected.Name));
        var progresses = BuildProgresses(data);

        return new UsageSnapshot(
            account,
            stats.Cost,
            stats.Tokens,
            stats.Requests,
            progress,
            refreshedAt,
            StatusFromUtilization(selected.Utilization),
            Progresses: progresses);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Sub2API request failed with HTTP {(int)response.StatusCode} ({response.StatusCode}).");
        }

        var payload = await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        if (payload is null)
        {
            throw new InvalidOperationException("Sub2API response was empty.");
        }

        if (payload is ISub2ApiResponse apiResponse && apiResponse.Code != 0)
        {
            throw new InvalidOperationException($"Sub2API returned code {apiResponse.Code}: {apiResponse.Message}");
        }

        return payload;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, Sub2ApiOptions options, string pathAndQuery, string apiKey)
    {
        var request = new HttpRequestMessage(method, new Uri(options.BaseUrl, pathAndQuery));
        request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
        return request;
    }

    private static string BuildAccountsPath(Sub2ApiOptions options)
        => "/api/v1/admin/accounts?page=1&page_size=50&platform=&type=&status=&privacy_mode=&group="
            + $"&search={Uri.EscapeDataString(options.AccountName)}"
            + "&sort_by=schedulable&sort_order=desc"
            + $"&timezone={Uri.EscapeDataString(options.Timezone)}";

    private static Sub2ApiUsageMode ResolveUsageMode(string mode, Sub2ApiAccountItem account)
        => mode.ToLowerInvariant() switch
        {
            "direct" => Sub2ApiUsageMode.Direct,
            "subscription" => Sub2ApiUsageMode.Subscription,
            "auto" when IsDirectAccount(account) => Sub2ApiUsageMode.Direct,
            "auto" when IsSubscriptionAccount(account) => Sub2ApiUsageMode.Subscription,
            "auto" => throw new InvalidOperationException(
                $"Sub2API account '{account.Name}' with platform '{account.Platform}' and type '{account.Type}' is not supported."),
            _ => throw new InvalidOperationException($"Unsupported Sub2API usage mode '{mode}'.")
        };

    private static bool IsDirectAccount(Sub2ApiAccountItem account)
        => string.Equals(account.Platform, "openai", StringComparison.OrdinalIgnoreCase)
            && string.Equals(account.Type, "apikey", StringComparison.OrdinalIgnoreCase);

    private static bool IsSubscriptionAccount(Sub2ApiAccountItem account)
        => string.Equals(account.Platform, "openai", StringComparison.OrdinalIgnoreCase)
            && string.Equals(account.Type, "oauth", StringComparison.OrdinalIgnoreCase);

    private static SelectedUsageWindow SelectUsageWindow(Sub2ApiUsageData data, string requestedWindow)
    {
        var normalized = string.IsNullOrWhiteSpace(requestedWindow) ? DefaultWindow : requestedWindow;
        var primary = GetWindow(data, normalized);
        if (primary is not null)
        {
            return new SelectedUsageWindow(normalized, primary);
        }

        var fallbackName = string.Equals(normalized, "five_hour", StringComparison.OrdinalIgnoreCase)
            ? "seven_day"
            : "five_hour";
        var fallback = GetWindow(data, fallbackName);
        if (fallback is not null)
        {
            return new SelectedUsageWindow(fallbackName, fallback);
        }

        throw new InvalidOperationException($"Sub2API usage response did not include '{normalized}' or '{fallbackName}'.");
    }

    private static Sub2ApiUsageWindow? GetWindow(Sub2ApiUsageData data, string window)
        => window.ToLowerInvariant() switch
        {
            "five_hour" => data.FiveHour,
            "seven_day" => data.SevenDay,
            _ => null
        };

    private static IReadOnlyList<UsageProgress> BuildProgresses(Sub2ApiUsageData data)
    {
        var progresses = new List<UsageProgress>(2);
        AddProgress(progresses, data.FiveHour, "5h");
        AddProgress(progresses, data.SevenDay, "7d");
        return progresses;
    }

    private static void AddProgress(List<UsageProgress> progresses, Sub2ApiUsageWindow? window, string label)
    {
        if (window is null)
        {
            return;
        }

        progresses.Add(new UsageProgress(
            window.Utilization,
            100,
            "%",
            UsageProgressKind.SubscriptionQuota,
            UsagePeriod.None,
            label));
    }

    private static string LabelForWindow(string window)
        => window.ToLowerInvariant() switch
        {
            "five_hour" => "5h",
            "seven_day" => "7d",
            _ => window
        };

    private static string StatusFromAccount(Sub2ApiAccountItem account)
        => string.Equals(account.Status, "active", StringComparison.OrdinalIgnoreCase)
            ? "OK"
            : account.Status ?? "Unknown";

    private static string StatusFromUtilization(decimal utilization)
        => utilization switch
        {
            >= 90 => "Warning",
            >= 75 => "Attention",
            _ => "OK"
        };

    private static UsageSnapshot Failure(ApiAccount account, string message)
        => new(
            account,
            0,
            0,
            0,
            null,
            DateTimeOffset.UtcNow,
            "Error",
            message);

    private enum Sub2ApiUsageMode
    {
        Direct,
        Subscription
    }

    private sealed record Sub2ApiOptions(
        Uri BaseUrl,
        string AccountName,
        string Timezone,
        string UsageMode,
        string Window)
    {
        public static Sub2ApiOptions FromAccount(ApiAccount account)
        {
            var options = account.Options ?? throw new InvalidOperationException("Sub2API account options are missing.");
            var baseUrl = Required(options, "baseUrl");
            var accountName = Required(options, "accountName");
            var timezone = Optional(options, "timezone", DefaultTimezone);
            var usageMode = Optional(options, "usageMode", DefaultUsageMode);
            var window = Optional(options, "window", DefaultWindow);

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
            {
                throw new InvalidOperationException("Sub2API baseUrl must be an absolute URL.");
            }

            return new Sub2ApiOptions(uri, accountName, timezone, usageMode, window);
        }

        private static string Required(IReadOnlyDictionary<string, string> options, string key)
        {
            if (!options.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException($"Sub2API option '{key}' is required.");
            }

            return value;
        }

        private static string Optional(IReadOnlyDictionary<string, string> options, string key, string defaultValue)
            => options.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
                ? value
                : defaultValue;
    }

    private interface ISub2ApiResponse
    {
        int Code { get; }

        string Message { get; }
    }

    private sealed record Sub2ApiResponse<T>(
        [property: JsonPropertyName("code")] int Code,
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("data")] T? Data) : ISub2ApiResponse;

    private sealed record Sub2ApiAccountsPage(
        [property: JsonPropertyName("items")] IReadOnlyList<Sub2ApiAccountItem> Items);

    private sealed record Sub2ApiAccountItem(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("platform")] string Platform,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("status")] string Status);

    private sealed record Sub2ApiTodayStatsRequest(
        [property: JsonPropertyName("account_ids")] IReadOnlyList<long> AccountIds);

    private sealed record Sub2ApiTodayStatsData(
        [property: JsonPropertyName("stats")] IReadOnlyDictionary<string, Sub2ApiStats> Stats);

    private sealed record Sub2ApiStats(
        [property: JsonPropertyName("requests")] long Requests,
        [property: JsonPropertyName("tokens")] long Tokens,
        [property: JsonPropertyName("cost")] decimal Cost);

    private sealed record Sub2ApiUsageData(
        [property: JsonPropertyName("updated_at")] DateTimeOffset? UpdatedAt,
        [property: JsonPropertyName("five_hour")] Sub2ApiUsageWindow? FiveHour,
        [property: JsonPropertyName("seven_day")] Sub2ApiUsageWindow? SevenDay);

    private sealed record Sub2ApiUsageWindow(
        [property: JsonPropertyName("utilization")] decimal Utilization,
        [property: JsonPropertyName("resets_at")] DateTimeOffset? ResetsAt,
        [property: JsonPropertyName("window_stats")] Sub2ApiStats? WindowStats);

    private sealed record SelectedUsageWindow(string Name, Sub2ApiUsageWindow Window)
    {
        public decimal Utilization => Window.Utilization;

        public Sub2ApiStats? WindowStats => Window.WindowStats;
    }
}
