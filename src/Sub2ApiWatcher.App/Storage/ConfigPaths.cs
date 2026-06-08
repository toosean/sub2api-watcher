namespace Sub2ApiWatcher.App.Storage;

public sealed class ConfigPaths
{
    private const string CurrentDirectoryName = "Sub2ApiWatcher";

    public ConfigPaths(string? appDataPath = null)
    {
        var root = appDataPath ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        ConfigDirectory = Path.Combine(root, CurrentDirectoryName);
        SettingsFile = Path.Combine(ConfigDirectory, "settings.yaml");
    }

    public string ConfigDirectory { get; }

    public string SettingsFile { get; }

    public void EnsureDirectory() => Directory.CreateDirectory(ConfigDirectory);
}
