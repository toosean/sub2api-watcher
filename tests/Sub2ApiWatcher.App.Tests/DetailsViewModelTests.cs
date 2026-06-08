using Sub2ApiWatcher.App.ViewModels;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Tests;

public sealed class DetailsViewModelTests
{
    [Fact]
    public void FromSnapshot_BuildsSingleProgressRowFromPrimaryProgress()
    {
        var snapshot = Snapshot(
            new UsageProgress(25, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "5h"));

        var row = AccountUsageRow.FromSnapshot(snapshot, isDarkTheme: false);

        var progress = Assert.Single(row.ProgressRows);
        Assert.Equal("5h", progress.Label);
        Assert.Equal(25, progress.ProgressValue);
        Assert.Equal("25%", progress.ProgressPercent);
    }

    [Fact]
    public void FromSnapshot_BuildsProgressRowsFromSnapshotProgresses()
    {
        var snapshot = new UsageSnapshot(
            Account(),
            1,
            2,
            3,
            new UsageProgress(35, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "5h"),
            DateTimeOffset.UtcNow,
            "OK",
            Progresses:
            [
                new UsageProgress(35, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "5h"),
                new UsageProgress(63, 100, "%", UsageProgressKind.SubscriptionQuota, UsagePeriod.None, "7d")
            ]);

        var row = AccountUsageRow.FromSnapshot(snapshot, isDarkTheme: false);

        Assert.Collection(
            row.ProgressRows,
            progress =>
            {
                Assert.Equal("5h", progress.Label);
                Assert.Equal(35, progress.ProgressValue);
                Assert.Equal("35%", progress.ProgressPercent);
            },
            progress =>
            {
                Assert.Equal("7d", progress.Label);
                Assert.Equal(63, progress.ProgressValue);
                Assert.Equal("63%", progress.ProgressPercent);
            });
    }

    private static UsageSnapshot Snapshot(UsageProgress? progress)
        => new(
            Account(),
            1,
            2,
            3,
            progress,
            DateTimeOffset.UtcNow,
            "OK");

    private static ApiAccount Account()
        => new("one", "One", "sub2api", new AccountSecret("key"));
}
