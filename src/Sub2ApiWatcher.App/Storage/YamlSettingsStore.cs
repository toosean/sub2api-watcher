using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using YamlDotNet.Core;
using Sub2ApiWatcher.Core.Sub2Api;

namespace Sub2ApiWatcher.App.Storage;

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

    private string SettingsFile => _configPaths.SettingsFile;

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken)
    {
        _configPaths.EnsureDirectory();
        if (!File.Exists(SettingsFile))
        {
            await SaveAsync(AppSettings.Default, cancellationToken);
            return AppSettings.Default;
        }

        var yaml = await File.ReadAllTextAsync(SettingsFile, cancellationToken);
        SettingsConfig? config;
        try
        {
            config = Deserializer.Deserialize<SettingsConfig>(yaml);
        }
        catch (YamlException ex)
        {
            throw new InvalidOperationException(
                "Failed to load settings.yaml. Check the YAML syntax and supported settings.",
                ex);
        }

        if (config is null)
        {
            return AppSettings.Default;
        }

        return new AppSettings(
            config.ThemeMode,
            config.Sub2Api.ToSettings(),
            Math.Max(1, config.RefreshIntervalMinutes));
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        _configPaths.EnsureDirectory();
        var yaml = Serializer.Serialize(SettingsConfig.FromSettings(settings));
        await File.WriteAllTextAsync(SettingsFile, yaml, cancellationToken);
    }

    private sealed class SettingsConfig
    {
        public AppThemeMode ThemeMode { get; init; } = AppThemeMode.System;

        public int RefreshIntervalMinutes { get; init; } = AppSettings.DefaultRefreshIntervalMinutes;

        public Sub2ApiSettingsConfig Sub2Api { get; init; } = new();

        public static SettingsConfig FromSettings(AppSettings settings)
            => new()
            {
                ThemeMode = settings.ThemeMode,
                RefreshIntervalMinutes = Math.Max(1, settings.RefreshIntervalMinutes),
                Sub2Api = Sub2ApiSettingsConfig.FromSettings(settings.Sub2Api)
            };
    }

    private sealed class Sub2ApiSettingsConfig
    {
        public string BaseUrl { get; init; } = Sub2ApiSettings.Default.BaseUrl.ToString();

        public string AdminApiKey { get; init; } = string.Empty;

        public string Timezone { get; init; } = Sub2ApiSettings.Default.Timezone;

        public int PageSize { get; init; } = Sub2ApiSettings.Default.PageSize;

        public string Window { get; init; } = Sub2ApiSettings.Default.Window;

        public ApiKeyQuotaUsageSettingsConfig ApiKeyQuotaUsage { get; init; } = new();

        public Sub2ApiSettings ToSettings()
        {
            var baseUrl = Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
                ? uri
                : Sub2ApiSettings.Default.BaseUrl;
            var pageSize = PageSize > 0 ? PageSize : Sub2ApiSettings.Default.PageSize;

            return new Sub2ApiSettings(
                baseUrl,
                AdminApiKey,
                string.IsNullOrWhiteSpace(Timezone) ? Sub2ApiSettings.Default.Timezone : Timezone,
                pageSize,
                string.IsNullOrWhiteSpace(Window) ? Sub2ApiSettings.Default.Window : Window,
                ApiKeyQuotaUsage.ToSettings());
        }

        public static Sub2ApiSettingsConfig FromSettings(Sub2ApiSettings settings)
            => new()
            {
                BaseUrl = settings.BaseUrl.ToString(),
                AdminApiKey = settings.AdminApiKey,
                Timezone = settings.Timezone,
                PageSize = settings.PageSize,
                Window = settings.Window,
                ApiKeyQuotaUsage = ApiKeyQuotaUsageSettingsConfig.FromSettings(settings.ApiKeyQuotaUsage)
            };
    }

    private sealed class ApiKeyQuotaUsageSettingsConfig
    {
        public List<ApiKeyQuotaUsageAccountSettingsConfig>? Accounts { get; init; } = [];

        public ApiKeyQuotaUsageSettings ToSettings()
            => new((Accounts ?? [])
                .Select(account => account.ToSettings())
                .ToList());

        public static ApiKeyQuotaUsageSettingsConfig FromSettings(ApiKeyQuotaUsageSettings settings)
            => new()
            {
                Accounts = settings.Accounts
                    .Select(ApiKeyQuotaUsageAccountSettingsConfig.FromSettings)
                    .ToList()
            };
    }

    private sealed class ApiKeyQuotaUsageAccountSettingsConfig
    {
        public string AccountName { get; init; } = string.Empty;

        public string Provider { get; init; } = string.Empty;

        public Dictionary<string, string>? Options { get; init; } = [];

        public ApiKeyQuotaUsageAccountSettings ToSettings()
            => new(
                AccountName,
                Provider,
                Options ?? []);

        public static ApiKeyQuotaUsageAccountSettingsConfig FromSettings(ApiKeyQuotaUsageAccountSettings settings)
            => new()
            {
                AccountName = settings.AccountName,
                Provider = settings.Provider,
                Options = settings.Options?.ToDictionary() ?? []
            };
    }
}
