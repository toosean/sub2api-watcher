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

    [Theory]
    [InlineData("apikey", "API Key")]
    [InlineData("api_key", "API Key")]
    [InlineData("api-key", "API Key")]
    [InlineData("oauth", "OAuth")]
    [InlineData("o_auth", "OAuth")]
    [InlineData("o-auth", "OAuth")]
    [InlineData("", "Unknown")]
    [InlineData("custom", "custom")]
    public void FromSnapshot_FormatsAccountType(string type, string expected)
    {
        var snapshot = new UsageSnapshot(
            Account(type),
            1,
            2,
            3,
            null,
            DateTimeOffset.UtcNow,
            "OK");

        var row = AccountUsageRow.FromSnapshot(snapshot, isDarkTheme: false);

        Assert.Equal(expected, row.Type);
    }

    [Theory]
    [InlineData("openai", "OpenAI")]
    [InlineData("OpenAI", "OpenAI")]
    [InlineData("", "Unknown")]
    [InlineData("custom", "custom")]
    public void FromSnapshot_FormatsAccountPlatform(string platform, string expected)
    {
        var snapshot = new UsageSnapshot(
            Account(platform: platform),
            1,
            2,
            3,
            null,
            DateTimeOffset.UtcNow,
            "OK");

        var row = AccountUsageRow.FromSnapshot(snapshot, isDarkTheme: false);

        Assert.Equal(expected, row.Platform);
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

    private static Sub2ApiAccount Account(string type = "oauth", string platform = "openai")
        => new(1, "One", platform, type, "active");
}
