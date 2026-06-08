using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageCache
{
    private readonly object _gate = new();
    private IReadOnlyList<UsageSnapshot> _snapshots = [];
    private IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> _summaries = CreateEmptySummaries();
    private UsageStatsPeriod _selectedPeriod = UsageStatsPeriod.All;

    public IReadOnlyList<UsageSnapshot> Snapshots
    {
        get
        {
            lock (_gate)
            {
                return _snapshots;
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

    public string? LastError { get; private set; }

    public event EventHandler? Changed;

    public void Update(IReadOnlyList<UsageSnapshot> snapshots, UsageSummary summary, string? lastError)
        => Update(
            snapshots,
            Enum.GetValues<UsageStatsPeriod>().ToDictionary(period => period, _ => summary),
            lastError);

    public void Update(
        IReadOnlyList<UsageSnapshot> snapshots,
        IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> summaries,
        string? lastError)
    {
        lock (_gate)
        {
            _snapshots = snapshots;
            _summaries = Enum.GetValues<UsageStatsPeriod>()
                .ToDictionary(
                    period => period,
                    period => summaries.TryGetValue(period, out var summary)
                        ? summary
                        : EmptySummary());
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

    private static IReadOnlyDictionary<UsageStatsPeriod, UsageSummary> CreateEmptySummaries()
        => Enum.GetValues<UsageStatsPeriod>().ToDictionary(period => period, _ => EmptySummary());

    private static UsageSummary EmptySummary()
        => new(0, 0, 0, null, 0, 0, null);
}
