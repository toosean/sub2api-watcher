namespace Sub2ApiWatcher.Core.Accounts;

public sealed record ApiAccount(
    string Id,
    string Name,
    string ProviderId,
    AccountSecret Secret,
    bool Enabled = true,
    IReadOnlyDictionary<string, string>? Options = null);
