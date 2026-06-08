namespace Sub2ApiWatcher.Core.Usage;

public sealed record UsagePeriod(DateTimeOffset? StartsAt, DateTimeOffset? EndsAt)
{
    public static UsagePeriod None { get; } = new(null, null);
}
