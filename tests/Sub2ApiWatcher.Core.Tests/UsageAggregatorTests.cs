using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Tests;

public sealed class UsageAggregatorTests
{
    [Fact]
    public void Aggregate_SumsTotalsAndFailures()
    {
        var now = DateTimeOffset.UtcNow;
        var snapshots = new[]
        {
            Snapshot(1, 10.50m, 100, 5, Progress(10, 20), now),
            Snapshot(2, 5.25m, 200, 7, Progress(5, 10), now.AddMinutes(1), "Error", "failed")
        };

        var summary = new UsageAggregator().Aggregate(snapshots);

        Assert.Equal(15.75m, summary.TotalCost);
        Assert.Equal(300, summary.TotalTokens);
        Assert.Equal(12, summary.TotalRequests);
        Assert.Equal(2, summary.AccountCount);
        Assert.Equal(1, summary.FailedAccountCount);
        Assert.Equal(now.AddMinutes(1), summary.LastRefreshedAt);
    }

    [Fact]
    public void Aggregate_ComputesOverallProgressFromAveragePrimaryPercentages()
    {
        var snapshots = new[]
        {
            Snapshot(1, 1, 0, 0, Progress(10, 100), DateTimeOffset.UtcNow),
            Snapshot(2, 1, 0, 0, Progress(90, 1000), DateTimeOffset.UtcNow)
        };

        var summary = new UsageAggregator().Aggregate(snapshots);

        Assert.NotNull(summary.OverallProgress);
        Assert.Equal(9.5m, summary.OverallProgress.Used);
        Assert.Equal(100, summary.OverallProgress.Limit);
        Assert.Equal(9.5m, summary.OverallProgress.Percentage);
    }

    [Fact]
    public void Aggregate_ExcludesMissingProgressFromOverallButKeepsTotals()
    {
        var snapshots = new[]
        {
            Snapshot(1, 3, 100, 1, null, DateTimeOffset.UtcNow),
            Snapshot(2, 4, 200, 2, Progress(5, 10), DateTimeOffset.UtcNow)
        };

        var summary = new UsageAggregator().Aggregate(snapshots);

        Assert.Equal(7, summary.TotalCost);
        Assert.Equal(300, summary.TotalTokens);
        Assert.Equal(3, summary.TotalRequests);
        Assert.Equal(50, summary.OverallProgress?.Percentage);
    }

    [Fact]
    public void Aggregate_UsesPrimaryProgressOnlyWhenSnapshotHasMultipleProgresses()
    {
        var snapshots = new[]
        {
            new UsageSnapshot(
                new Sub2ApiAccount(1, "one", "openai", "apikey", "active"),
                1,
                0,
                0,
                Progress(50, 100),
                DateTimeOffset.UtcNow,
                "OK",
                Progresses:
                [
                    Progress(50, 100),
                    Progress(80, 100)
                ]),
            Snapshot(2, 1, 0, 0, Progress(10, 100), DateTimeOffset.UtcNow)
        };

        var summary = new UsageAggregator().Aggregate(snapshots);

        Assert.Equal(30, summary.OverallProgress?.Used);
        Assert.Equal(100, summary.OverallProgress?.Limit);
        Assert.Equal(30, summary.OverallProgress?.Percentage);
    }

    [Fact]
    public void Aggregate_ExcludesZeroLimitProgressFromOverall()
    {
        var snapshots = new[]
        {
            Snapshot(1, 1, 0, 0, Progress(50, 0), DateTimeOffset.UtcNow),
            Snapshot(2, 1, 0, 0, Progress(25, 100), DateTimeOffset.UtcNow)
        };

        var summary = new UsageAggregator().Aggregate(snapshots);

        Assert.Equal(25, summary.OverallProgress?.Percentage);
    }

    private static UsageSnapshot Snapshot(
        long id,
        decimal cost,
        long tokens,
        long requests,
        UsageProgress? progress,
        DateTimeOffset refreshedAt,
        string status = "OK",
        string? error = null)
        => new(
            new Sub2ApiAccount(id, id.ToString(), "openai", "apikey", "active"),
            cost,
            tokens,
            requests,
            progress,
            refreshedAt,
            status,
            error);

    private static UsageProgress Progress(decimal used, decimal limit)
        => new(used, limit, "$", UsageProgressKind.CreditBalance, UsagePeriod.None);
}
