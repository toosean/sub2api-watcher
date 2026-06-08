namespace Sub2ApiWatcher.App.Storage;

public sealed record AppSettings(AppThemeMode ThemeMode)
{
    public static AppSettings Default { get; } = new(AppThemeMode.System);
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}
