namespace Sub2ApiWatcher.Core.Usage;

public sealed record UsageStatsTotals(
    UsageStatsPeriod Period,
    decimal TotalCost,
    long TotalTokens,
    long TotalRequests,
    DateTimeOffset RefreshedAt);
