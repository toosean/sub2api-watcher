using Sub2ApiWatcher.Core.Accounts;

namespace Sub2ApiWatcher.Core.Usage;

public sealed record UsageSnapshot(
    Sub2ApiAccount Account,
    decimal Cost,
    long Tokens,
    long Requests,
    UsageProgress? Progress,
    DateTimeOffset RefreshedAt,
    string Status,
    string? ErrorMessage = null,
    IReadOnlyList<UsageProgress>? Progresses = null,
    bool HasCurrentUsageStats = true)
{
    public bool IsSuccess => ErrorMessage is null;
}
