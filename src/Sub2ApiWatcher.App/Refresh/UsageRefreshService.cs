using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageRefreshService : IDisposable
{
    private readonly ISettingsStore _settingsStore;
    private readonly Sub2ApiUsageService _usageService;
    private readonly UsageAggregator _aggregator;
    private readonly UsageCache _cache;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private CancellationTokenSource? _timerCancellation;
    private Task? _timerTask;

    public UsageRefreshService(
        ISettingsStore settingsStore,
        Sub2ApiUsageService usageService,
        UsageAggregator aggregator,
        UsageCache cache)
    {
        _settingsStore = settingsStore;
        _usageService = usageService;
        _aggregator = aggregator;
        _cache = cache;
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
            AppSettings settings;
            IReadOnlyList<Sub2ApiAccount> accounts;
            try
            {
                settings = await _settingsStore.LoadAsync(cancellationToken);
                accounts = await _usageService.GetActiveAccountsAsync(settings.Sub2Api, cancellationToken);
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
            var errorsByAccountId = new Dictionary<long, string>();
            var updateGate = new object();

            Publish();

            try
            {
                var snapshots = await _usageService.GetUsageSnapshotsAsync(
                    settings.Sub2Api,
                    accounts,
                    snapshot =>
                    {
                        lock (updateGate)
                        {
                            snapshotsByAccountId[snapshot.Account.Id] = PreservePreviousOnFailure(snapshot);
                            UpdateError(snapshot);
                        }

                        Publish();
                    },
                    cancellationToken);

                lock (updateGate)
                {
                    foreach (var snapshot in snapshots)
                    {
                        snapshotsByAccountId[snapshot.Account.Id] = PreservePreviousOnFailure(snapshot);
                        UpdateError(snapshot);
                    }
                }

                Publish();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _cache.Update(_cache.Snapshots, _cache.Summary, ex.Message);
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

            UsageSnapshot PreservePreviousOnFailure(UsageSnapshot snapshot)
                => snapshot.IsSuccess || !existing.TryGetValue(snapshot.Account.Id, out var previous)
                    ? snapshot
                    : previous with { Status = "Error", ErrorMessage = snapshot.ErrorMessage };

            void UpdateError(UsageSnapshot snapshot)
            {
                if (snapshot.IsSuccess)
                {
                    errorsByAccountId.Remove(snapshot.Account.Id);
                    return;
                }

                errorsByAccountId[snapshot.Account.Id] = $"{snapshot.Account.Name}: {snapshot.ErrorMessage}";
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

        while (!cancellationToken.IsCancellationRequested)
        {
            var settings = await _settingsStore.LoadAsync(cancellationToken);
            await Task.Delay(settings.RefreshInterval, cancellationToken);
            await RefreshAsync(cancellationToken);
        }
    }

    private static UsageSnapshot LoadingSnapshot(Sub2ApiAccount account, UsageSnapshot? previous)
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
