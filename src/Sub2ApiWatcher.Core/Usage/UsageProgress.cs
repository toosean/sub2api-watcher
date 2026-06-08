namespace Sub2ApiWatcher.Core.Usage;

public enum UsageProgressKind
{
    CreditBalance,
    SubscriptionQuota,
    ProviderDefined
}

public sealed record UsageProgress(
    decimal Used,
    decimal Limit,
    string Unit,
    UsageProgressKind Kind,
    UsagePeriod Period,
    string? Label = null)
{
    public decimal Percentage => Limit <= 0 ? 0 : Math.Clamp(Used / Limit * 100, 0, 100);

    public bool CanAggregateWith(UsageProgress other)
        => string.Equals(Unit, other.Unit, StringComparison.OrdinalIgnoreCase);
}
