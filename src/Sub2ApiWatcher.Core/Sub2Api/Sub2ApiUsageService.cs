using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed class Sub2ApiUsageService
{
    private const string DefaultWindow = "five_hour";
    private readonly HttpClient _httpClient;
    private readonly IReadOnlyList<IApiKeyQuotaUsageQuery> _apiKeyQuotaUsageQueries;

    public Sub2ApiUsageService(
        HttpClient httpClient,
        IEnumerable<IApiKeyQuotaUsageQuery>? apiKeyQuotaUsageQueries = null)
    {
        _httpClient = httpClient;
        _apiKeyQuotaUsageQueries = apiKeyQuotaUsageQueries?.ToList() ?? [];
    }

    public async Task<IReadOnlyList<Sub2ApiAccount>> GetActiveAccountsAsync(
        Sub2ApiSettings settings,
        CancellationToken cancellationToken)
        => (await GetActiveAccountRecordsAsync(settings, cancellationToken))
            .Select(record => record.Account)
            .ToList();

    public async Task<IReadOnlyList<Sub2ApiAccountRecord>> GetActiveAccountRecordsAsync(
        Sub2ApiSettings settings,
        CancellationToken cancellationToken)
    {
        ValidateSettings(settings);

        var accounts = new List<Sub2ApiAccountRecord>();
        var page = 1;
        var pages = 1;
        do
        {
            var request = CreateRequest(
                HttpMethod.Get,
                settings,
                BuildAccountsPath(settings, page));
            var response = await SendAsync<Sub2ApiResponse<Sub2ApiAccountsPage>>(request, cancellationToken);
            var data = response.Data ?? throw new InvalidOperationException("Sub2API accounts response did not include data.");
            accounts.AddRange(data.Items
                .Where(item => item.Schedulable)
                .Select(item => new Sub2ApiAccountRecord(
                    new Sub2ApiAccount(item.Id, item.Name, item.Platform, item.Type, item.Status),
                    item.Credentials?.ApiKey)));

            pages = Math.Max(data.Pages, 1);
            page++;
        }
        while (page <= pages);

        return accounts;
    }

    public Task<UsageStatsTotals> GetUsageStatsAsync(
        Sub2ApiSettings settings,
        UsageStatsPeriod period,
        CancellationToken cancellationToken)
        => GetUsageStatsAsync(settings, period, null, DateTimeOffset.UtcNow, cancellationToken);

    public async Task<UsageStatsTotals> GetUsageStatsAsync(
        Sub2ApiSettings settings,
        UsageStatsPeriod period,
        long? accountId,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        ValidateSettings(settings);

        var range = GetUsageStatsDateRange(period, settings.Timezone, utcNow);
        var request = CreateRequest(
            HttpMethod.Get,
            settings,
            BuildUsageStatsPath(settings, range, accountId));
        var response = await SendAsync<Sub2ApiResponse<Sub2ApiUsageStatsData>>(request, cancellationToken);
        var data = response.Data ?? throw new InvalidOperationException("Sub2API usage stats response did not include data.");

        return new UsageStatsTotals(
            period,
            data.TotalCost,
            data.TotalTokens,
            data.TotalRequests,
            DateTimeOffset.UtcNow);
    }

    public static UsageStatsDateRange GetUsageStatsDateRange(
        UsageStatsPeriod period,
        string timezone,
        DateTimeOffset utcNow)
    {
        var timeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById(timezone);
        var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, timeZoneInfo).Date);

        return period switch
        {
            UsageStatsPeriod.Today => new UsageStatsDateRange(localDate, localDate),
            UsageStatsPeriod.Month => new UsageStatsDateRange(new DateOnly(localDate.Year, localDate.Month, 1), localDate),
            UsageStatsPeriod.All => new UsageStatsDateRange(new DateOnly(1970, 1, 1), localDate),
            _ => throw new ArgumentOutOfRangeException(nameof(period), period, "Unknown usage stats period.")
        };
    }

    public async Task<IReadOnlyList<UsageSnapshot>> GetUsageSnapshotsAsync(
        Sub2ApiSettings settings,
        IReadOnlyList<Sub2ApiAccount> accounts,
        UsageStatsPeriod period,
        DateTimeOffset utcNow,
        Action<UsageSnapshot>? snapshotUpdated,
        CancellationToken cancellationToken)
        => await GetUsageSnapshotsAsync(
            settings,
            accounts.Select(account => new Sub2ApiAccountRecord(account, null)).ToList(),
            period,
            utcNow,
            snapshotUpdated,
            cancellationToken);

    public async Task<IReadOnlyList<UsageSnapshot>> GetUsageSnapshotsAsync(
        Sub2ApiSettings settings,
        IReadOnlyList<Sub2ApiAccountRecord> accountRecords,
        UsageStatsPeriod period,
        DateTimeOffset utcNow,
        Action<UsageSnapshot>? snapshotUpdated,
        CancellationToken cancellationToken)
    {
        ValidateSettings(settings);

        var snapshots = accountRecords.ToDictionary(
            record => record.Account.Id,
            record => LoadingSnapshot(record.Account));

        var accountTasks = accountRecords
            .Select(async record =>
            {
                var snapshot = await GetAccountSnapshotAsync(settings, record, period, utcNow, cancellationToken);
                snapshotUpdated?.Invoke(snapshot);
                return snapshot;
            })
            .ToArray();

        foreach (var task in accountTasks)
        {
            var snapshot = await task;
            snapshots[snapshot.Account.Id] = snapshot;
        }

        return accountRecords.Select(record => snapshots[record.Account.Id]).ToList();
    }

    private async Task<UsageSnapshot> GetAccountSnapshotAsync(
        Sub2ApiSettings settings,
        Sub2ApiAccountRecord accountRecord,
        UsageStatsPeriod period,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var account = accountRecord.Account;
        UsageStatsTotals stats;
        try
        {
            stats = await GetUsageStatsAsync(settings, period, account.Id, utcNow, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Failure(account, ex.Message, hasCurrentUsageStats: false);
        }

        if (IsSubscriptionAccount(account))
        {
            try
            {
                var usage = await GetSubscriptionUsageAsync(settings, account, cancellationToken);
                return new UsageSnapshot(
                    account,
                    stats.TotalCost,
                    stats.TotalTokens,
                    stats.TotalRequests,
                    usage.Progress,
                    usage.RefreshedAt,
                    usage.Status,
                    Progresses: usage.Progresses);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new UsageSnapshot(
                    account,
                    stats.TotalCost,
                    stats.TotalTokens,
                    stats.TotalRequests,
                    null,
                    stats.RefreshedAt,
                    "Error",
                    ex.Message);
            }
        }

        if (IsDirectAccount(account))
        {
            var quotaConfig = FindApiKeyQuotaUsageConfig(settings, account);
            if (quotaConfig is null)
            {
                return new UsageSnapshot(
                    account,
                    stats.TotalCost,
                    stats.TotalTokens,
                    stats.TotalRequests,
                    null,
                    stats.RefreshedAt,
                    StatusFromAccount(account));
            }

            try
            {
                var progresses = await GetApiKeyQuotaUsageAsync(
                    accountRecord,
                    quotaConfig,
                    period,
                    cancellationToken);
                var progress = progresses.FirstOrDefault();
                var highestPercentage = progresses.Max(item => item.Percentage);
                return new UsageSnapshot(
                    account,
                    stats.TotalCost,
                    stats.TotalTokens,
                    stats.TotalRequests,
                    progress,
                    stats.RefreshedAt,
                    StatusFromUtilization(highestPercentage),
                    Progresses: progresses);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new UsageSnapshot(
                    account,
                    stats.TotalCost,
                    stats.TotalTokens,
                    stats.TotalRequests,
                    null,
                    stats.RefreshedAt,
                    "Error",
                    ex.Message);
            }
        }

        return new UsageSnapshot(
            account,
            stats.TotalCost,
            stats.TotalTokens,
            stats.TotalRequests,
            null,
            stats.RefreshedAt,
            "Error",
            $"Sub2API account '{account.Name}' with platform '{account.Platform}' and type '{account.Type}' is not supported.");
    }

    private async Task<SubscriptionUsage> GetSubscriptionUsageAsync(
        Sub2ApiSettings settings,
        Sub2ApiAccount account,
        CancellationToken cancellationToken)
    {
        var request = CreateRequest(
            HttpMethod.Get,
            settings,
            $"/api/v1/admin/accounts/{account.Id}/usage?timezone={Uri.EscapeDataString(settings.Timezone)}");
        var response = await SendAsync<Sub2ApiResponse<Sub2ApiUsageData>>(request, cancellationToken);
        var data = response.Data ?? throw new InvalidOperationException("Sub2API usage response did not include data.");
        var selected = SelectUsageWindow(data, settings.Window);

        var refreshedAt = data.UpdatedAt ?? DateTimeOffset.UtcNow;
        var progress = new UsageProgress(
            selected.Utilization,
            100,
            "%",
            UsageProgressKind.SubscriptionQuota,
            UsagePeriod.None,
            LabelForWindow(selected.Name));
        var progresses = BuildProgresses(data);

        return new SubscriptionUsage(
            progress,
            progresses,
            refreshedAt,
            StatusFromUtilization(selected.Utilization));
    }

    private async Task<IReadOnlyList<UsageProgress>> GetApiKeyQuotaUsageAsync(
        Sub2ApiAccountRecord accountRecord,
        ApiKeyQuotaUsageAccountSettings settings,
        UsageStatsPeriod period,
        CancellationToken cancellationToken)
    {
        var account = accountRecord.Account;
        if (string.IsNullOrWhiteSpace(settings.Provider))
        {
            throw new InvalidOperationException($"API key quota usage provider is required for account '{account.Name}'.");
        }

        if (string.IsNullOrWhiteSpace(accountRecord.ApiKey))
        {
            throw new InvalidOperationException($"credentials.api_key is missing for account '{account.Name}'.");
        }

        var query = _apiKeyQuotaUsageQueries.FirstOrDefault(item =>
            string.Equals(item.Provider, settings.Provider, StringComparison.OrdinalIgnoreCase));
        if (query is null)
        {
            throw new InvalidOperationException(
                $"API key quota usage provider '{settings.Provider}' is not implemented for account '{account.Name}'.");
        }

        var request = new ApiKeyQuotaUsageRequest(account, accountRecord.ApiKey, settings, period);
        var progresses = await query.GetUsageAsync(request, cancellationToken);
        if (progresses.Count == 0)
        {
            throw new InvalidOperationException(
                $"API key quota usage provider '{settings.Provider}' did not return quota usage data for account '{account.Name}'.");
        }

        return progresses;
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

    private static HttpRequestMessage CreateRequest(HttpMethod method, Sub2ApiSettings settings, string pathAndQuery)
    {
        var request = new HttpRequestMessage(method, new Uri(settings.BaseUrl, pathAndQuery));
        request.Headers.TryAddWithoutValidation("x-api-key", settings.AdminApiKey);
        return request;
    }

    private static string BuildAccountsPath(Sub2ApiSettings settings, int page)
        => $"/api/v1/admin/accounts?page={page}&page_size={settings.PageSize}"
            + "&platform=&type=&status=&privacy_mode=&group=&search="
            + "&sort_by=schedulable&sort_order=desc"
            + $"&timezone={Uri.EscapeDataString(settings.Timezone)}";

    private static string BuildUsageStatsPath(Sub2ApiSettings settings, UsageStatsDateRange range, long? accountId)
        => $"/api/v1/admin/usage/stats?start_date={range.StartDate:yyyy-MM-dd}"
            + $"&end_date={range.EndDate:yyyy-MM-dd}"
            + (accountId is null ? string.Empty : $"&account_id={accountId.Value}")
            + $"&timezone={Uri.EscapeDataString(settings.Timezone)}";

    private static void ValidateSettings(Sub2ApiSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.AdminApiKey))
        {
            throw new InvalidOperationException("Sub2API admin API key is required. Set sub2Api.adminApiKey in settings.yaml.");
        }

        if (settings.PageSize <= 0)
        {
            throw new InvalidOperationException("Sub2API page size must be greater than zero.");
        }
    }

    private static bool IsDirectAccount(Sub2ApiAccount account)
        => string.Equals(account.Type, "apikey", StringComparison.OrdinalIgnoreCase);

    private static bool IsSubscriptionAccount(Sub2ApiAccount account)
        => string.Equals(account.Platform, "openai", StringComparison.OrdinalIgnoreCase)
            && string.Equals(account.Type, "oauth", StringComparison.OrdinalIgnoreCase);

    private static ApiKeyQuotaUsageAccountSettings? FindApiKeyQuotaUsageConfig(
        Sub2ApiSettings settings,
        Sub2ApiAccount account)
        => settings.ApiKeyQuotaUsage.Accounts.FirstOrDefault(config =>
            string.Equals(NormalizeAccountName(config.AccountName), NormalizeAccountName(account.Name), StringComparison.Ordinal));

    private static string NormalizeAccountName(string? name)
        => name?.Trim() ?? string.Empty;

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

    private static string StatusFromAccount(Sub2ApiAccount account)
        => string.Equals(account.Status, "active", StringComparison.OrdinalIgnoreCase)
            ? "OK"
            : account.Status;

    private static string StatusFromUtilization(decimal utilization)
        => utilization switch
        {
            >= 90 => "Warning",
            >= 75 => "Attention",
            _ => "OK"
        };

    private static UsageSnapshot LoadingSnapshot(Sub2ApiAccount account)
        => new(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Loading", HasCurrentUsageStats: false);

    private static UsageSnapshot Failure(Sub2ApiAccount account, string message, bool hasCurrentUsageStats = true)
        => new(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Error", message, HasCurrentUsageStats: hasCurrentUsageStats);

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
        [property: JsonPropertyName("items")] IReadOnlyList<Sub2ApiAccountItem> Items,
        [property: JsonPropertyName("pages")] int Pages);

    private sealed record Sub2ApiAccountItem(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("platform")] string Platform,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("schedulable")] bool Schedulable,
        [property: JsonPropertyName("credentials")] Sub2ApiAccountCredentials? Credentials);

    private sealed record Sub2ApiAccountCredentials(
        [property: JsonPropertyName("api_key")] string? ApiKey);

    private sealed record Sub2ApiStats(
        [property: JsonPropertyName("requests")] long Requests,
        [property: JsonPropertyName("tokens")] long Tokens,
        [property: JsonPropertyName("cost")] decimal Cost);

    private sealed record Sub2ApiUsageStatsData(
        [property: JsonPropertyName("total_requests")] long TotalRequests,
        [property: JsonPropertyName("total_tokens")] long TotalTokens,
        [property: JsonPropertyName("total_cost")] decimal TotalCost);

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

    private sealed record SubscriptionUsage(
        UsageProgress Progress,
        IReadOnlyList<UsageProgress> Progresses,
        DateTimeOffset RefreshedAt,
        string Status);
}
