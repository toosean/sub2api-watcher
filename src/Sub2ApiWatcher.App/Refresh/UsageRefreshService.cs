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
            try
            {
                settings = await _settingsStore.LoadAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _cache.Update(_cache.Snapshots, _cache.Summary, ex.Message);
                return;
            }

            var period = _cache.SelectedPeriod;
            if (string.IsNullOrWhiteSpace(settings.Sub2Api.AdminApiKey))
            {
                _cache.Update(
                    period,
                    _cache.Snapshots,
                    _cache.Summary,
                    isSummaryLoading: false,
                    "Sub2API admin API key is required. Set sub2Api.adminApiKey in settings.yaml.");
                return;
            }

            var utcNow = DateTimeOffset.UtcNow;
            try
            {
                _ = Sub2ApiUsageService.GetUsageStatsDateRange(
                    period,
                    settings.Sub2Api.Timezone,
                    utcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _cache.Update(period, _cache.Snapshots, _cache.Summary, isSummaryLoading: false, ex.Message);
                return;
            }

            var previousSnapshots = _cache.GetSnapshots(period);
            var previousSummary = _cache.GetSummary(period);
            _cache.Update(period, previousSnapshots, previousSummary, isSummaryLoading: true, _cache.LastError);

            var statsTask = LoadStatsAsync(settings.Sub2Api, period, utcNow, cancellationToken);
            IReadOnlyList<Sub2ApiAccountRecord> accountRecords;
            try
            {
                accountRecords = await _usageService.GetActiveAccountRecordsAsync(settings.Sub2Api, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var failedAccountsStatsResult = await statsTask;
                var aggregate = _aggregator.Aggregate(previousSnapshots);
                _cache.Update(
                    period,
                    previousSnapshots,
                    MergeStatsWithAggregate(period, aggregate, failedAccountsStatsResult.Totals),
                    isSummaryLoading: false,
                    CombineErrors(ex.Message, failedAccountsStatsResult.ErrorMessage));
                return;
            }

            var accounts = accountRecords.Select(record => record.Account).ToList();
            var existing = previousSnapshots.ToDictionary(snapshot => snapshot.Account.Id);
            var snapshotsByAccountId = accounts.ToDictionary(
                account => account.Id,
                account => LoadingSnapshot(account, existing.GetValueOrDefault(account.Id)));
            var errorsByAccountId = new Dictionary<long, string>();
            var updateGate = new object();
            StatsLoadResult? statsResult = null;

            Publish();

            try
            {
                var usageTask = _usageService.GetUsageSnapshotsAsync(
                    settings.Sub2Api,
                    accountRecords,
                    period,
                    utcNow,
                    snapshot =>
                    {
                        lock (updateGate)
                        {
                            snapshotsByAccountId[snapshot.Account.Id] = PreservePreviousOnStatsFailure(snapshot);
                            UpdateError(snapshot);
                        }

                        Publish();
                    },
                    cancellationToken);

                statsResult = await statsTask;
                Publish();

                var snapshots = await usageTask;
                lock (updateGate)
                {
                    foreach (var snapshot in snapshots)
                    {
                        snapshotsByAccountId[snapshot.Account.Id] = PreservePreviousOnStatsFailure(snapshot);
                        UpdateError(snapshot);
                    }
                }

                Publish();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                statsResult ??= await statsTask;
                var currentSnapshots = _cache.GetSnapshots(period);
                var aggregate = _aggregator.Aggregate(currentSnapshots);
                _cache.Update(
                    period,
                    currentSnapshots,
                    MergeStatsWithAggregate(period, aggregate, statsResult.Totals),
                    isSummaryLoading: false,
                    CombineErrors(ex.Message, statsResult.ErrorMessage));
            }

            void Publish()
            {
                IReadOnlyList<UsageSnapshot> snapshots;
                string? lastError;
                UsageSummary summary;
                bool isSummaryLoading;
                lock (updateGate)
                {
                    snapshots = accounts.Select(account => snapshotsByAccountId[account.Id]).ToList();
                    lastError = errorsByAccountId.Count == 0
                        ? null
                        : string.Join(Environment.NewLine, errorsByAccountId.Values);
                    lastError = CombineErrors(lastError, statsResult?.ErrorMessage);
                    summary = MergeStatsWithAggregate(period, _aggregator.Aggregate(snapshots), statsResult?.Totals);
                    isSummaryLoading = statsResult is null;
                }

                _cache.Update(period, snapshots, summary, isSummaryLoading, lastError);
            }

            UsageSnapshot PreservePreviousOnStatsFailure(UsageSnapshot snapshot)
                => snapshot.HasCurrentUsageStats || !existing.TryGetValue(snapshot.Account.Id, out var previous)
                    ? snapshot
                    : previous with { Status = "Error", ErrorMessage = snapshot.ErrorMessage, HasCurrentUsageStats = false };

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

    private async Task<StatsLoadResult> LoadStatsAsync(
        Sub2ApiSettings settings,
        UsageStatsPeriod period,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        try
        {
            var totals = await _usageService.GetUsageStatsAsync(
                settings,
                period,
                null,
                utcNow,
                cancellationToken);
            return new StatsLoadResult(totals, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new StatsLoadResult(null, $"{period}: {ex.Message}");
        }
    }

    private UsageSummary MergeStatsWithAggregate(
        UsageStatsPeriod period,
        UsageSummary aggregate,
        UsageStatsTotals? statsTotals)
    {
        if (statsTotals is not null)
        {
            return aggregate with
            {
                TotalCost = statsTotals.TotalCost,
                TotalTokens = statsTotals.TotalTokens,
                TotalRequests = statsTotals.TotalRequests
            };
        }

        var previous = _cache.GetSummary(period);
        return aggregate with
        {
            TotalCost = previous.TotalCost,
            TotalTokens = previous.TotalTokens,
            TotalRequests = previous.TotalRequests
        };
    }

    private static string? CombineErrors(params string?[] errors)
    {
        var messages = errors
            .Where(error => !string.IsNullOrWhiteSpace(error))
            .ToList();

        return messages.Count == 0
            ? null
            : string.Join(Environment.NewLine, messages);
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
            ? new UsageSnapshot(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Loading", HasCurrentUsageStats: false)
            : previous with { Status = "Loading", ErrorMessage = null, HasCurrentUsageStats = false };

    private sealed record StatsLoadResult(
        UsageStatsTotals? Totals,
        string? ErrorMessage);

    public void Dispose()
    {
        _timerCancellation?.Cancel();
        _timerCancellation?.Dispose();
        _refreshLock.Dispose();
    }
}
