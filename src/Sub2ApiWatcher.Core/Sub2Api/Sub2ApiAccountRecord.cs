using Sub2ApiWatcher.Core.Accounts;

namespace Sub2ApiWatcher.Core.Sub2Api;

public sealed record Sub2ApiAccountRecord(
    Sub2ApiAccount Account,
    string? ApiKey);
