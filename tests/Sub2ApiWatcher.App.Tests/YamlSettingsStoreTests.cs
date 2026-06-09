using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.Core.Sub2Api;

namespace Sub2ApiWatcher.App.Tests;

public sealed class YamlSettingsStoreTests
{
    [Fact]
    public async Task LoadAsync_CreatesDefaultSettingsWhenMissing()
    {
        using var temp = new TempDirectory();
        var store = new YamlSettingsStore(new ConfigPaths(temp.Path));

        var settings = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(AppThemeMode.System, settings.ThemeMode);
        Assert.Equal(new Uri("https://sub2api.mingji.me"), settings.Sub2Api.BaseUrl);
        Assert.Equal("", settings.Sub2Api.AdminApiKey);
        Assert.Equal("Asia/Hong_Kong", settings.Sub2Api.Timezone);
        Assert.Equal(20, settings.Sub2Api.PageSize);
        Assert.Equal("five_hour", settings.Sub2Api.Window);
        Assert.Empty(settings.Sub2Api.ApiKeyQuotaUsage.Accounts);
        Assert.Equal(5, settings.RefreshIntervalMinutes);
        var settingsFile = Path.Combine(temp.Path, "Sub2ApiWatcher", "settings.yaml");
        Assert.True(File.Exists(settingsFile));
        var yaml = await File.ReadAllTextAsync(settingsFile);
        Assert.Contains("apiKeyQuotaUsage", yaml);
        Assert.Contains("accounts", yaml);
        Assert.DoesNotContain("admin-key", yaml);
        Assert.DoesNotContain("password", yaml);
    }

    [Fact]
    public async Task LoadAsync_InvalidYamlReportsSafeMessageWithoutSecretValues()
    {
        using var temp = new TempDirectory();
        var settingsDirectory = Path.Combine(temp.Path, "Sub2ApiWatcher");
        Directory.CreateDirectory(settingsDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(settingsDirectory, "settings.yaml"),
            """
            themeMode: System
            sub2Api:
              adminApiKey: admin-secret
              apiKeyQuotaUsage:
                accounts: [
                  accountName: Direct
                  options:
                    password: provider-secret
            """);
        var store = new YamlSettingsStore(new ConfigPaths(temp.Path));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.LoadAsync(CancellationToken.None));

        Assert.Contains("Failed to load settings.yaml", exception.Message);
        Assert.DoesNotContain("admin-secret", exception.Message);
        Assert.DoesNotContain("provider-secret", exception.Message);
    }

    [Fact]
    public async Task SaveAsync_PersistsThemeModeAndSub2ApiSettings()
    {
        using var temp = new TempDirectory();
        var store = new YamlSettingsStore(new ConfigPaths(temp.Path));
        var sub2ApiSettings = new Sub2ApiSettings(
            new Uri("https://sub2api.example"),
            "admin-key",
            "UTC",
            50,
            "seven_day",
            new ApiKeyQuotaUsageSettings([
                new ApiKeyQuotaUsageAccountSettings(
                    "Direct",
                    "openai",
                    new Dictionary<string, string> { ["region"] = "hk" })
            ]));

        await store.SaveAsync(new AppSettings(AppThemeMode.Dark, sub2ApiSettings, 2), CancellationToken.None);

        var settings = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(AppThemeMode.Dark, settings.ThemeMode);
        Assert.Equal(sub2ApiSettings.BaseUrl, settings.Sub2Api.BaseUrl);
        Assert.Equal(sub2ApiSettings.AdminApiKey, settings.Sub2Api.AdminApiKey);
        Assert.Equal(sub2ApiSettings.Timezone, settings.Sub2Api.Timezone);
        Assert.Equal(sub2ApiSettings.PageSize, settings.Sub2Api.PageSize);
        Assert.Equal(sub2ApiSettings.Window, settings.Sub2Api.Window);
        var quotaAccount = Assert.Single(settings.Sub2Api.ApiKeyQuotaUsage.Accounts);
        Assert.Equal("Direct", quotaAccount.AccountName);
        Assert.Equal("openai", quotaAccount.Provider);
        Assert.Equal("hk", quotaAccount.Options["region"]);
        Assert.Equal(2, settings.RefreshIntervalMinutes);
        Assert.Equal(TimeSpan.FromMinutes(2), settings.RefreshInterval);
    }
}
