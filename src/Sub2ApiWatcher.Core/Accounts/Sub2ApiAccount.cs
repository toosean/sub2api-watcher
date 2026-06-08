namespace Sub2ApiWatcher.Core.Accounts;

public sealed record Sub2ApiAccount(
    long Id,
    string Name,
    string Platform,
    string Type,
    string Status);
