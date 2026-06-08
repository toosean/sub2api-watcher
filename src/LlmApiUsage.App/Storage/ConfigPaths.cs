namespace LlmApiUsage.App.Storage;

public sealed class ConfigPaths
{
    public ConfigPaths(string? appDataPath = null)
    {
        var root = appDataPath ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        ConfigDirectory = Path.Combine(root, "LlmApiUsage");
        AccountsFile = Path.Combine(ConfigDirectory, "accounts.yaml");
    }

    public string ConfigDirectory { get; }

    public string AccountsFile { get; }
}
