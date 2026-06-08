using Sub2ApiWatcher.App.Storage;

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
        Assert.True(File.Exists(Path.Combine(temp.Path, "Sub2ApiWatcher", "settings.yaml")));
    }

    [Fact]
    public async Task SaveAsync_PersistsThemeMode()
    {
        using var temp = new TempDirectory();
        var store = new YamlSettingsStore(new ConfigPaths(temp.Path));

        await store.SaveAsync(new AppSettings(AppThemeMode.Dark), CancellationToken.None);

        var settings = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(AppThemeMode.Dark, settings.ThemeMode);
    }

}
