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
        Assert.Equal(5, settings.RefreshIntervalMinutes);
        Assert.True(File.Exists(Path.Combine(temp.Path, "Sub2ApiWatcher", "settings.yaml")));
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
            "seven_day");

        await store.SaveAsync(new AppSettings(AppThemeMode.Dark, sub2ApiSettings, 2), CancellationToken.None);

        var settings = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(AppThemeMode.Dark, settings.ThemeMode);
        Assert.Equal(sub2ApiSettings, settings.Sub2Api);
        Assert.Equal(2, settings.RefreshIntervalMinutes);
        Assert.Equal(TimeSpan.FromMinutes(2), settings.RefreshInterval);
    }
}
