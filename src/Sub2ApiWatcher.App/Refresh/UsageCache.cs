using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.App.Refresh;

public sealed class UsageCache
{
    private readonly object _gate = new();
    private IReadOnlyList<UsageSnapshot> _snapshots = [];
    private UsageSummary _summary = new(0, 0, 0, null, 0, 0, null);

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
                return _summary;
            }
        }
    }

    public string? LastError { get; private set; }

    public event EventHandler? Changed;

    public void Update(IReadOnlyList<UsageSnapshot> snapshots, UsageSummary summary, string? lastError)
    {
        lock (_gate)
        {
            _snapshots = snapshots;
            _summary = summary;
            LastError = lastError;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
