using LlmApiUsage.Core.Accounts;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace LlmApiUsage.App.Storage;

public sealed class YamlAccountStore : IAccountStore
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull)
        .Build();

    private readonly ConfigPaths _configPaths;

    public YamlAccountStore(ConfigPaths configPaths)
    {
        _configPaths = configPaths;
    }

    public string AccountsFilePath => _configPaths.AccountsFile;

    public string ConfigDirectoryPath => _configPaths.ConfigDirectory;

    public async Task<IReadOnlyList<ApiAccount>> LoadEnabledAccountsAsync(CancellationToken cancellationToken)
    {
        await EnsureDefaultConfigAsync(cancellationToken);

        var yaml = await File.ReadAllTextAsync(_configPaths.AccountsFile, cancellationToken);
        var config = Deserializer.Deserialize<AccountsConfig>(yaml) ?? new AccountsConfig();

        return config.Accounts
            .Where(account => account.Enabled)
            .Select(account => new ApiAccount(
                account.Id,
                account.Name,
                account.ProviderId,
                new AccountSecret(account.ApiKey),
                account.Enabled,
                account.Options))
            .ToList();
    }

    public async Task EnsureDefaultConfigAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_configPaths.ConfigDirectory);
        if (File.Exists(_configPaths.AccountsFile))
        {
            return;
        }

        var config = new AccountsConfig
        {
            Accounts =
            [
                new AccountConfig
                {
                    Id = "mock-primary",
                    Name = "Mock Primary",
                    ProviderId = "mock",
                    ApiKey = "dev-key-1",
                    Enabled = true
                },
                new AccountConfig
                {
                    Id = "mock-research",
                    Name = "Mock Research",
                    ProviderId = "mock",
                    ApiKey = "dev-key-2",
                    Enabled = true
                },
                new AccountConfig
                {
                    Id = "mock-backup",
                    Name = "Mock Backup",
                    ProviderId = "mock",
                    ApiKey = "dev-key-3",
                    Enabled = true
                }
            ]
        };

        var yaml = Serializer.Serialize(config);
        await File.WriteAllTextAsync(_configPaths.AccountsFile, yaml, cancellationToken);
    }

    private sealed class AccountsConfig
    {
        public List<AccountConfig> Accounts { get; init; } = [];
    }

    private sealed class AccountConfig
    {
        public string Id { get; init; } = "";

        public string Name { get; init; } = "";

        public string ProviderId { get; init; } = "";

        public string ApiKey { get; init; } = "";

        public bool Enabled { get; init; } = true;

        public Dictionary<string, string>? Options { get; init; }
    }
}
