using Sub2ApiWatcher.Core.Sub2Api;

namespace Sub2ApiWatcher.App.Storage;

public sealed record AppSettings(AppThemeMode ThemeMode, Sub2ApiSettings Sub2Api, int RefreshIntervalMinutes)
{
    public const int DefaultRefreshIntervalMinutes = 5;

    public static AppSettings Default { get; } = new(
        AppThemeMode.System,
        Sub2ApiSettings.Default,
        DefaultRefreshIntervalMinutes);

    public AppSettings WithThemeMode(AppThemeMode themeMode) => this with { ThemeMode = themeMode };

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(Math.Max(1, RefreshIntervalMinutes));
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}
