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

        var unit = progressItems
            .GroupBy(progress => progress.Unit, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .First()
            .Key;

        var compatibleItems = progressItems
            .Where(progress => string.Equals(progress.Unit, unit, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var used = compatibleItems.Sum(progress => progress.Used);
        var limit = compatibleItems.Sum(progress => progress.Limit);

        return new UsageProgress(
            used,
            limit,
            unit,
            UsageProgressKind.ProviderDefined,
            UsagePeriod.None);
    }
}
