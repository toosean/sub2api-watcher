using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace LlmApiUsage.App.Storage;

public sealed class YamlSettingsStore : ISettingsStore
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();

    private readonly ConfigPaths _configPaths;

    public YamlSettingsStore(ConfigPaths configPaths)
    {
        _configPaths = configPaths;
    }

    private string SettingsFile => Path.Combine(_configPaths.ConfigDirectory, "settings.yaml");

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_configPaths.ConfigDirectory);
        if (!File.Exists(SettingsFile))
        {
            await SaveAsync(AppSettings.Default, cancellationToken);
            return AppSettings.Default;
        }

        var yaml = await File.ReadAllTextAsync(SettingsFile, cancellationToken);
        var config = Deserializer.Deserialize<SettingsConfig>(yaml);
        return config is null ? AppSettings.Default : new AppSettings(config.ThemeMode);
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_configPaths.ConfigDirectory);
        var yaml = Serializer.Serialize(new SettingsConfig { ThemeMode = settings.ThemeMode });
        await File.WriteAllTextAsync(SettingsFile, yaml, cancellationToken);
    }

    private sealed class SettingsConfig
    {
        public AppThemeMode ThemeMode { get; init; } = AppThemeMode.System;
    }
}
