namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed record Sub2ApiSettings(
    Uri BaseUrl,
    string AdminApiKey,
    string Timezone,
    int PageSize,
    string Window)
{
    public static Sub2ApiSettings Default { get; } = new(
        new Uri("https://sub2api.mingji.me"),
        string.Empty,
        "Asia/Hong_Kong",
        20,
        "five_hour");
}
