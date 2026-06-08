namespace Sub2ApiWatcher.Core.Usage;

public sealed class UsageAggregator
{
    public UsageSummary Aggregate(IEnumerable<UsageSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);

        var snapshotList = snapshots.ToList();
        var totalCost = snapshotList.Sum(snapshot => snapshot.Cost);
        var totalTokens = snapshotList.Sum(snapshot => snapshot.Tokens);
        var totalRequests = snapshotList.Sum(snapshot => snapshot.Requests);
        var failedCount = snapshotList.Count(snapshot => !snapshot.IsSuccess);
        DateTimeOffset? lastRefreshedAt = snapshotList.Count == 0
            ? null
            : snapshotList.Max(snapshot => snapshot.RefreshedAt);

        var progressItems = snapshotList
            .Select(snapshot => snapshot.Progress)
            .Where(progress => progress is { Limit: > 0 })
            .Cast<UsageProgress>()
            .ToList();

        var overallProgress = BuildOverallProgress(progressItems);

        return new UsageSummary(
            totalCost,
            totalTokens,
            totalRequests,
            overallProgress,
            snapshotList.Count,
            failedCount,
            lastRefreshedAt);
    }

    private static UsageProgress? BuildOverallProgress(IReadOnlyCollection<UsageProgress> progressItems)
    {
        if (progressItems.Count == 0)
        {
            return null;
        }

        var averagePercentage = progressItems.Average(progress => progress.Percentage);

        return new UsageProgress(
            averagePercentage,
            100,
            "%",
            UsageProgressKind.ProviderDefined,
            UsagePeriod.None);
    }
}
