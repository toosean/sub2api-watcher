using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Providers;

public interface IUsageProvider
{
    string Id { get; }

    Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken);
}
