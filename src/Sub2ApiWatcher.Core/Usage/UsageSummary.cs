namespace Sub2ApiWatcher.Core.Usage;

public sealed record UsageSummary(
    decimal TotalCost,
    long TotalTokens,
    long TotalRequests,
    UsageProgress? OverallProgress,
    int AccountCount,
    int FailedAccountCount,
    DateTimeOffset? LastRefreshedAt);
