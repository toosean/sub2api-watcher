using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageCache
{
    private readonly object _gate = new();
    private IReadOnlyDictionary<UsageStatsPeriod, IReadOnlyList<UsageSnapshot>> _snapshots = CreateEmptySnapshots();
    private IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> _summaries = CreateEmptySummaries();
    private IReadOnlySet<UsageStatsPeriod> _summaryLoadingPeriods = new HashSet<UsageStatsPeriod>();
    private UsageStatsPeriod _selectedPeriod = UsageStatsPeriod.All;

    public IReadOnlyList<UsageSnapshot> Snapshots
    {
        get
        {
            lock (_gate)
            {
                return _snapshots[_selectedPeriod];
            }
        }
    }

    public UsageSummary Summary
    {
        get
        {
            lock (_gate)
            {
                return _summaries[_selectedPeriod];
            }
        }
    }

    public UsageStatsPeriod SelectedPeriod
    {
        get
        {
            lock (_gate)
            {
                return _selectedPeriod;
            }
        }
    }

    public bool IsSummaryLoading
    {
        get
        {
            lock (_gate)
            {
                return _summaryLoadingPeriods.Contains(_selectedPeriod);
            }
        }
    }

    public string? LastError { get; private set; }

    public event EventHandler? Changed;

    public void Update(IReadOnlyList<UsageSnapshot> snapshots, UsageSummary summary, string? lastError)
        => Update(
            SelectedPeriod,
            snapshots,
            summary,
            isSummaryLoading: false,
            lastError);

    public void Update(
        UsageStatsPeriod period,
        IReadOnlyList<UsageSnapshot> snapshots,
        UsageSummary summary,
        bool isSummaryLoading,
        string? lastError)
    {
        lock (_gate)
        {
            _snapshots = _snapshots.ToDictionary(
                item => item.Key,
                item => item.Key == period ? snapshots : item.Value);
            _summaries = _summaries.ToDictionary(
                item => item.Key,
                item => item.Key == period ? summary : item.Value);
            var loading = _summaryLoadingPeriods.ToHashSet();
            if (isSummaryLoading)
            {
                loading.Add(period);
            }
            else
            {
                loading.Remove(period);
            }

            _summaryLoadingPeriods = loading;
            LastError = lastError;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public UsageSummary GetSummary(UsageStatsPeriod period)
    {
        lock (_gate)
        {
            return _summaries[period];
        }
    }

    public IReadOnlyList<UsageSnapshot> GetSnapshots(UsageStatsPeriod period)
    {
        lock (_gate)
        {
            return _snapshots[period];
        }
    }

    public void SelectPeriod(UsageStatsPeriod period)
    {
        lock (_gate)
        {
            if (_selectedPeriod == period)
            {
                return;
            }

            _selectedPeriod = period;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static IReadOnlyDictionary<UsageStatsPeriod, IReadOnlyList<UsageSnapshot>> CreateEmptySnapshots()
        => Enum.GetValues<UsageStatsPeriod>().ToDictionary(period => period, _ => (IReadOnlyList<UsageSnapshot>)[]);

    private static IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> CreateEmptySummaries()
        => Enum.GetValues<UsageStatsPeriod>().ToDictionary(period => period, _ => EmptySummary());

    private static UsageSummary EmptySummary()
        => new(0, 0, 0, null, 0, 0, null);
}
