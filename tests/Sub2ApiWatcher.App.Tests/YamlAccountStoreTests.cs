using Sub2ApiWatcher.App.Storage;

namespace Sub2ApiWatcher.App.Tests;

public sealed class YamlAccountStoreTests
{
    [Fact]
    public async Task LoadEnabledAccountsAsync_CreatesDefaultConfigWhenMissing()
    {
        using var temp = new TempDirectory();
        var store = new YamlAccountStore(new ConfigPaths(temp.Path));

        var accounts = await store.LoadEnabledAccountsAsync(CancellationToken.None);

        Assert.True(File.Exists(store.AccountsFilePath));
        Assert.EndsWith("accounts.yaml", store.AccountsFilePath);
        Assert.Equal(3, accounts.Count);
        Assert.All(accounts, account => Assert.True(account.Enabled));
        Assert.All(accounts, account => Assert.Equal("mock", account.ProviderId));
    }

    [Fact]
    public async Task LoadEnabledAccountsAsync_IgnoresDisabledAccounts()
    {
        using var temp = new TempDirectory();
        var configDirectory = Path.Combine(temp.Path, "Sub2ApiWatcher");
        Directory.CreateDirectory(configDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(configDirectory, "accounts.yaml"),
            """
            accounts:
              - id: enabled
                name: Enabled
                providerId: mock
                apiKey: key
                enabled: true
              - id: disabled
                name: Disabled
                providerId: mock
                apiKey: key
                enabled: false
            """);

        var store = new YamlAccountStore(new ConfigPaths(temp.Path));

        var accounts = await store.LoadEnabledAccountsAsync(CancellationToken.None);

        Assert.Single(accounts);
        Assert.Equal("enabled", accounts[0].Id);
    }

    [Fact]
    public async Task LoadEnabledAccountsAsync_LoadsProviderOptions()
    {
        using var temp = new TempDirectory();
        var configDirectory = Path.Combine(temp.Path, "Sub2ApiWatcher");
        Directory.CreateDirectory(configDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(configDirectory, "accounts.yaml"),
            """
            accounts:
              - id: sub2api-plus
                name: OpenAI Plus
                providerId: sub2api
                apiKey: admin-key
                enabled: true
                options:
                  baseUrl: https://sub2api.example
                  accountName: Lethanhcon.gquoc01@gmail.com
                  timezone: Asia/Hong_Kong
                  usageMode: auto
                  window: five_hour
            """);

        var store = new YamlAccountStore(new ConfigPaths(temp.Path));

        var accounts = await store.LoadEnabledAccountsAsync(CancellationToken.None);

        var account = Assert.Single(accounts);
        Assert.Equal("sub2api", account.ProviderId);
        Assert.NotNull(account.Options);
        Assert.Equal("https://sub2api.example", account.Options["baseUrl"]);
        Assert.Equal("Lethanhcon.gquoc01@gmail.com", account.Options["accountName"]);
        Assert.Equal("five_hour", account.Options["window"]);
    }
}
