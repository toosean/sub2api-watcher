using Sub2ApiWatcher.Core.Accounts;
using Sub2ApiWatcher.Core.Usage;

namespace Sub2ApiWatcher.Core.Sub2Api;

public interface IApiKeyQuotaUsageQuery
{
    string Provider { get; }

    Task<IReadOnlyList<UsageProgress>> GetUsageAsync(
        ApiKeyQuotaUsageRequest request,
        CancellationToken cancellationToken);
}

public sealed record ApiKeyQuotaUsageRequest(
    Sub2ApiAccount Account,
    string ApiKey,
    ApiKeyQuotaUsageAccountSettings Settings,
    UsageStatsPeriod Period);
