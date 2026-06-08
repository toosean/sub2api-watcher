using LlmApiUsage.Core.Accounts;
using LlmApiUsage.Core.Usage;

namespace LlmApiUsage.Core.Providers;

public interface IUsageProvider
{
    string Id { get; }

    Task<UsageSnapshot> GetUsageAsync(ApiAccount account, CancellationToken cancellationToken);
}
