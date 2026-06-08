using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Providers;

public sealed class MockUsageProvider : IUsageProvider
{
    public string Id => "mock";

    public async Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        await Task.Delay(Random.Shared.Next(350, 1400), cancellationToken);

        var seed = StableHash(account.Id);
        var cost = Math.Round(4m + seed % 2500 / 100m, 2);
        var tokens = 400_000L + seed % 13_000_000L;
        var requests = 250L + seed % 25_000L;
        var limit = 30m + seed % 70;
        var used = Math.Min(cost, limit);
        var refreshedAt = DateTimeOffset.UtcNow;

        var progress = new UsageProgress(
            used,
            limit,
            "$",
            UsageProgressKind.CreditBalance,
            UsagePeriod.None);

        return new UsageSnapshot(
            account,
            cost,
            tokens,
            requests,
            progress,
            refreshedAt,
            StatusFor(progress.Percentage));
    }

    private static string StatusFor(decimal percentage)
        => percentage switch
        {
            >= 90 => "Warning",
            >= 75 => "Attention",
            _ => "OK"
        };

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 23;
            foreach (var character in value)
            {
                hash = hash * 31 + character;
            }

            return Math.Abs(hash);
        }
    }
}
