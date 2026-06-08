using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Providers;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageRefreshService : IDisposable
{
    private readonly IAccountStore _accountStore;
    private readonly UsageProviderRegistry _providerRegistry;
    private readonly UsageAggregator _aggregator;
    private readonly UsageCache _cache;
    private readonly TimeSpan _refreshInterval;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private CancellationTokenSource? _timerCancellation;
    private Task? _timerTask;

    public UsageRefreshService(
        IAccountStore accountStore,
        UsageProviderRegistry providerRegistry,
        UsageAggregator aggregator,
        UsageCache cache,
        TimeSpan? refreshInterval = null)
    {
        _accountStore = accountStore;
        _providerRegistry = providerRegistry;
        _aggregator = aggregator;
        _cache = cache;
        _refreshInterval = refreshInterval ?? TimeSpan.FromMinutes(5);
    }

    public void Start()
    {
        if (_timerTask is not null)
        {
            return;
        }

        _timerCancellation = new CancellationTokenSource();
        _timerTask = RunTimerAsync(_timerCancellation.Token);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (!await _refreshLock.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            IReadOnlyList<ApiAccount> accounts;
            try
            {
                accounts = await _accountStore.LoadEnabledAccountsAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _cache.Update(_cache.Snapshots, _cache.Summary, ex.Message);
                return;
            }

            var existing = _cache.Snapshots.ToDictionary(snapshot => snapshot.Account.Id);
            var snapshotsByAccountId = accounts.ToDictionary(
                account => account.Id,
                account => LoadingSnapshot(account, existing.GetValueOrDefault(account.Id)));
            var errorsByAccountId = new Dictionary<string, string>();
            var updateGate = new object();

            Publish();

            var refreshTasks = accounts.Select(RefreshAccountAsync).ToArray();
            await Task.WhenAll(refreshTasks);

            async Task RefreshAccountAsync(ApiAccount account)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var provider = _providerRegistry.GetRequired(account.ProviderId);
                    var snapshot = await provider.GetUsageAsync(account, cancellationToken);
                    lock (updateGate)
                    {
                        snapshotsByAccountId[account.Id] = snapshot;
                        errorsByAccountId.Remove(account.Id);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lock (updateGate)
                    {
                        errorsByAccountId[account.Id] = $"{account.Name}: {ex.Message}";
                        snapshotsByAccountId[account.Id] = existing.TryGetValue(account.Id, out var previous)
                        ? previous with { Status = "Error", ErrorMessage = ex.Message }
                        : FailedSnapshot(account, ex.Message);
                    }
                }

                Publish();
            }

            void Publish()
            {
                IReadOnlyList<UsageSnapshot> snapshots;
                string? lastError;
                lock (updateGate)
                {
                    snapshots = accounts.Select(account => snapshotsByAccountId[account.Id]).ToList();
                    lastError = errorsByAccountId.Count == 0
                        ? null
                        : string.Join(Environment.NewLine, errorsByAccountId.Values);
                }

                var summary = _aggregator.Aggregate(snapshots);
                _cache.Update(snapshots, summary, lastError);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task RunTimerAsync(CancellationToken cancellationToken)
    {
        await RefreshAsync(cancellationToken);

        using var timer = new PeriodicTimer(_refreshInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await RefreshAsync(cancellationToken);
        }
    }

    private static UsageSnapshot FailedSnapshot(ApiAccount account, string errorMessage)
        => new(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Error", errorMessage);

    private static UsageSnapshot LoadingSnapshot(ApiAccount account, UsageSnapshot? previous)
        => previous is null
            ? new UsageSnapshot(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Loading")
            : previous with { Status = "Loading", ErrorMessage = null };

    public void Dispose()
    {
        _timerCancellation?.Cancel();
        _timerCancellation?.Dispose();
        _refreshLock.Dispose();
    }
}
