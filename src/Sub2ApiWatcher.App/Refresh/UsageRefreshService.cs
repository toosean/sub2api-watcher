using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Sub2Api;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageRefreshService : IDisposable
{
    private static readonly UsageStatsPeriod[] StatsPeriods = Enum.GetValues<UsageStatsPeriod>();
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

            if (string.IsNullOrWhiteSpace(settings.Sub2Api.AdminApiKey))
            {
                _cache.Update(
                    _cache.Snapshots,
                    CurrentSummaries(),
                    "Sub2API admin API key is required. Set sub2Api.adminApiKey in settings.yaml.");
                return;
            }

            var utcNow = DateTimeOffset.UtcNow;
            try
            {
                _ = Sub2ApiUsageService.GetUsageStatsDateRange(
                    UsageStatsPeriod.Today,
                    settings.Sub2Api.Timezone,
                    utcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _cache.Update(_cache.Snapshots, CurrentSummaries(), ex.Message);
                return;
            }

            var statsTask = LoadStatsAsync(settings.Sub2Api, utcNow, cancellationToken);
            IReadOnlyList<Sub2ApiAccount> accounts;
            try
            {
                accounts = await _usageService.GetActiveAccountsAsync(settings.Sub2Api, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var failedAccountsStatsResult = await statsTask;
                var aggregate = _aggregator.Aggregate(_cache.Snapshots);
                _cache.Update(
                    _cache.Snapshots,
                    MergeStatsWithAggregate(aggregate, failedAccountsStatsResult.Totals),
                    CombineErrors(ex.Message, failedAccountsStatsResult.ErrorMessage));
                return;
            }

            var existing = _cache.Snapshots.ToDictionary(snapshot => snapshot.Account.Id);
            var snapshotsByAccountId = accounts.ToDictionary(
                account => account.Id,
                account => LoadingSnapshot(account, existing.GetValueOrDefault(account.Id)));
            var errorsByAccountId = new Dictionary<long, string>();
            var updateGate = new object();
            StatsLoadResult? statsResult = null;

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

                statsResult = await statsTask;
                Publish();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                statsResult ??= await statsTask;
                var aggregate = _aggregator.Aggregate(_cache.Snapshots);
                _cache.Update(
                    _cache.Snapshots,
                    MergeStatsWithAggregate(aggregate, statsResult.Totals),
                    CombineErrors(ex.Message, statsResult.ErrorMessage));
            }

            void Publish()
            {
                IReadOnlyList<UsageSnapshot> snapshots;
                string? lastError;
                IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> summaries;
                lock (updateGate)
                {
                    snapshots = accounts.Select(account => snapshotsByAccountId[account.Id]).ToList();
                    lastError = errorsByAccountId.Count == 0
                        ? null
                        : string.Join(Environment.NewLine, errorsByAccountId.Values);
                    lastError = CombineErrors(lastError, statsResult?.ErrorMessage);
                    summaries = MergeStatsWithAggregate(_aggregator.Aggregate(snapshots), statsResult?.Totals);
                }

                _cache.Update(snapshots, summaries, lastError);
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

    private async Task<StatsLoadResult> LoadStatsAsync(
        Sub2ApiSettings settings,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var totals = new Dictionary<UsageStatsPeriod, UsageStatsTotals>();
        var errors = new List<string>();

        foreach (var period in StatsPeriods)
        {
            try
            {
                totals[period] = await _usageService.GetUsageStatsAsync(
                    settings,
                    period,
                    utcNow,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"{period}: {ex.Message}");
            }
        }

        return new StatsLoadResult(
            totals,
            errors.Count == 0 ? null : string.Join(Environment.NewLine, errors));
    }

    private IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> CurrentSummaries()
        => StatsPeriods.ToDictionary(period => period, _cache.GetSummary);

    private IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> MergeStatsWithAggregate(
        UsageSummary aggregate,
        IReadOnlyDictionary<UsageStatsPeriod, UsageStatsTotals>? statsTotals)
        => StatsPeriods.ToDictionary(
            period => period,
            period =>
            {
                if (statsTotals is not null && statsTotals.TryGetValue(period, out var totals))
                {
                    return aggregate with
                    {
                        TotalCost = totals.TotalCost,
                        TotalTokens = totals.TotalTokens,
                        TotalRequests = totals.TotalRequests
                    };
                }

                var previous = _cache.GetSummary(period);
                return aggregate with
                {
                    TotalCost = previous.TotalCost,
                    TotalTokens = previous.TotalTokens,
                    TotalRequests = previous.TotalRequests
                };
            });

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
            ? new UsageSnapshot(account, 0, 0, 0, null, DateTimeOffset.UtcNow, "Loading")
            : previous with { Status = "Loading", ErrorMessage = null };

    private sealed record StatsLoadResult(
        IReadOnlyDictionary<UsageStatsPeriod, UsageStatsTotals> Totals,
        string? ErrorMessage);

    public void Dispose()
    {
        _timerCancellation?.Cancel();
        _timerCancellation?.Dispose();
        _refreshLock.Dispose();
    }
}
