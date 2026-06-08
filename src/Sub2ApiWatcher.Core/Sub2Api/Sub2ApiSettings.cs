namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed record Sub2ApiSettings(
    Uri BaseUrl,
    string AdminApiKey,
    string Timezone,
    int PageSize,
    string Window,
    ApiKeyQuotaUsageSettings ApiKeyQuotaUsage)
{
    public Sub2ApiSettings(
        Uri baseUrl,
        string adminApiKey,
        string timezone,
        int pageSize,
        string window)
        : this(baseUrl, adminApiKey, timezone, pageSize, window, ApiKeyQuotaUsageSettings.Empty)
    {
    }

    public static Sub2ApiSettings Default { get; } = new(
        new Uri("https://sub2api.mingji.me"),
        string.Empty,
        "Asia/Hong_Kong",
        20,
        "five_hour",
        ApiKeyQuotaUsageSettings.Empty);
}

public sealed record ApiKeyQuotaUsageSettings(
    IReadOnlyList<ApiKeyQuotaUsageAccountSettings> Accounts)
{
    public static ApiKeyQuotaUsageSettings Empty { get; } = new([]);
}

public sealed record ApiKeyQuotaUsageAccountSettings(
    string AccountName,
    string Provider,
    IReadOnlyDictionary<string, string> Options);
