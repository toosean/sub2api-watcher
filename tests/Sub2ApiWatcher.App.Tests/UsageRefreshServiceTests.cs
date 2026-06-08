using Sub2ApiWatcher.App.Refresh;
using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Providers;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Tests;

public sealed class UsageRefreshServiceTests
{
    [Fact]
    public async Task RefreshAsync_PublishesLoadingSnapshotsBeforeProviderCompletes()
    {
        var account = new ApiAccount("one", "One", "test", new AccountSecret("key"));
        var cache = new UsageCache();
        var provider = new ControlledProvider();
        var service = new UsageRefreshService(
            new StaticAccountStore(account),
            new UsageProviderRegistry([provider]),
            new UsageAggregator(),
            cache,
            TimeSpan.FromMinutes(10));

        var refreshTask = service.RefreshAsync(CancellationToken.None);
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

        var loadingSnapshot = Assert.Single(cache.Snapshots);
        Assert.Equal("Loading", loadingSnapshot.Status);

        provider.Complete.SetResult();
        await refreshTask.WaitAsync(TimeSpan.FromSeconds(2));

        var finishedSnapshot = Assert.Single(cache.Snapshots);
        Assert.Equal("OK", finishedSnapshot.Status);
    }

    [Fact]
    public async Task RefreshAsync_RefreshesAccountsInParallel()
    {
        var first = new ApiAccount("one", "One", "test", new AccountSecret("key"));
        var second = new ApiAccount("two", "Two", "test", new AccountSecret("key"));
        var cache = new UsageCache();
        var provider = new CountingProvider();
        var service = new UsageRefreshService(
            new StaticAccountStore(first, second),
            new UsageProviderRegistry([provider]),
            new UsageAggregator(),
            cache,
            TimeSpan.FromMinutes(10));

        var refreshTask = service.RefreshAsync(CancellationToken.None);
        await provider.BothStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(2, provider.StartedCount);

        provider.Complete.SetResult();
        await refreshTask.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task RefreshAsync_PreservesPreviousSnapshotWhenProviderFails()
    {
        var account = new ApiAccount("one", "One", "test", new AccountSecret("key"));
        var cache = new UsageCache();
        var provider = new ToggleProvider();
        var service = new UsageRefreshService(
            new StaticAccountStore(account),
            new UsageProviderRegistry([provider]),
            new UsageAggregator(),
            cache,
            TimeSpan.FromMinutes(10));

        await service.RefreshAsync(CancellationToken.None);
        provider.ShouldFail = true;
        await service.RefreshAsync(CancellationToken.None);

        var snapshot = Assert.Single(cache.Snapshots);
        Assert.Equal(12.34m, snapshot.Cost);
        Assert.Equal(567, snapshot.Tokens);
        Assert.Equal("Error", snapshot.Status);
        Assert.Equal("provider failed", snapshot.ErrorMessage);
        Assert.Equal(1, cache.Summary.FailedAccountCount);
        Assert.Contains("One", cache.LastError);
    }

    private sealed class ToggleProvider : IUsageProvider
    {
        public string Id => "test";

        public bool ShouldFail { get; set; }

        public Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken)
        {
            if (ShouldFail)
            {
                throw new InvalidOperationException("provider failed");
            }

            return Task.FromResult(new UsageSnapshot(
                account,
                12.34m,
                567,
                8,
                new UsageProgress(12.34m, 30m, "$", UsageProgressKind.CreditBalance, UsagePeriod.None),
                DateTimeOffset.UtcNow,
                "OK"));
        }
    }

    private sealed class ControlledProvider : IUsageProvider
    {
        public string Id => "test";

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Complete { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Complete.Task.WaitAsync(cancellationToken);
            return SuccessfulSnapshot(account);
        }
    }

    private sealed class CountingProvider : IUsageProvider
    {
        private int _startedCount;

        public string Id => "test";

        public TaskCompletionSource BothStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Complete { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int StartedCount => _startedCount;

        public async Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _startedCount) == 2)
            {
                BothStarted.TrySetResult();
            }

            await Complete.Task.WaitAsync(cancellationToken);
            return SuccessfulSnapshot(account);
        }
    }

    private sealed class StaticAccountStore : IAccountStore
    {
        private readonly IReadOnlyList<ApiAccount> _accounts;

        public StaticAccountStore(params ApiAccount[] accounts)
        {
            _accounts = accounts;
        }

        public string AccountsFilePath => "accounts.yaml";

        public string ConfigDirectoryPath => ".";

        public Task<IReadOnlyList<ApiAccount>> LoadEnabledAccountsAsync(CancellationToken cancellationToken)
            => Task.FromResult(_accounts);

        public Task EnsureDefaultConfigAsync(CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private static UsageSnapshot SuccessfulSnapshot(ApiAccount account)
        => new(
            account,
            12.34m,
            567,
            8,
            new UsageProgress(12.34m, 30m, "$", UsageProgressKind.CreditBalance, UsagePeriod.None),
            DateTimeOffset.UtcNow,
            "OK");
}
