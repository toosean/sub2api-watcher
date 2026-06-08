using LlmApiUsage.Core.Accounts;

namespace LlmApiUsage.Core.Usage;

public sealed record UsageSnapshot(
    ApiAccount Account,
    decimal Cost,
    long Tokens,
    long Requests,
    UsageProgress? Progress,
    DateTimeOffset RefreshedAt,
    string Status,
    string? ErrorMessage = null,
    IReadOnlyList<UsageProgress>? Progresses = null)
{
    public bool IsSuccess => ErrorMessage is null;
}
