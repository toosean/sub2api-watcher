using LlmApiUsage.Core.Accounts;

namespace LlmApiUsage.App.Storage;

public interface IAccountStore
{
    string AccountsFilePath { get; }

    string ConfigDirectoryPath { get; }

    Task<IReadOnlyList<ApiAccount>> LoadEnabledAccountsAsync(CancellationToken cancellationToken);

    Task EnsureDefaultConfigAsync(CancellationToken cancellationToken);
}
