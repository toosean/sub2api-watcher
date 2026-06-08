using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Sub2ApiWatcher.App.Platform.Windows;
using Sub2ApiWatcher.App.Refresh;
using Sub2ApiWatcher.App.Services.Tray;
using Sub2ApiWatcher.App.Services.Theme;
using Sub2ApiWatcher.App.Storage;
using Sub2ApiWatcher.App.ViewModels;
using Sub2ApiWatcher.App.Views;
using Sub2ApiWatcher.Core.Providers;
using Sub2ApiWatcher.Core.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace Sub2ApiWatcher.App;

public partial class App : Avalonia.Application
{
    private ServiceProvider? _services;
    private WindowsTrayService? _trayService;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
            _services = BuildServices(desktop);
            _trayService = _services.GetRequiredService<WindowsTrayService>();
            _trayService.Initialize();
            _services.GetRequiredService<UsageRefreshService>().Start();
            desktop.MainWindow = _trayService.GetOrCreateDetailsWindow();
            desktop.Exit += (_, _) =>
            {
                _trayService.Dispose();
                _services.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();

        if (_services is not null)
        {
            _ = InitializeThemeAsync(_services.GetRequiredService<AppThemeService>());
        }
    }

    private static async Task InitializeThemeAsync(AppThemeService themeService)
    {
        try
        {
            await themeService.InitializeAsync(CancellationToken.None);
        }
        catch
        {
            // Keep the app usable even if persisted theme settings cannot be loaded.
        }
    }

    private static ServiceProvider BuildServices(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var services = new ServiceCollection();

        services.AddSingleton(new ConfigPaths());
        services.AddSingleton<IAccountStore, YamlAccountStore>();
        services.AddSingleton<ISettingsStore, YamlSettingsStore>();
        services.AddSingleton<AppThemeService>();
        services.AddSingleton<UsageCache>();
        services.AddSingleton<UsageAggregator>();
        services.AddSingleton<IUsageProvider, MockUsageProvider>();
        services.AddHttpClient<Sub2ApiUsageProvider>();
        services.AddSingleton<IUsageProvider>(provider => provider.GetRequiredService<Sub2ApiUsageProvider>());
        services.AddSingleton<UsageProviderRegistry>();
        services.AddSingleton<UsageRefreshService>();
        services.AddSingleton<SummaryPopupViewModel>();
        services.AddTransient<DetailsViewModel>();
        services.AddTransient<DetailsWindow>(provider => new DetailsWindow
        {
            DataContext = provider.GetRequiredService<DetailsViewModel>()
        });
        services.AddSingleton<Func<DetailsWindow>>(provider => () => provider.GetRequiredService<DetailsWindow>());
        services.AddSingleton<TrayWindowPositioner>();
        services.AddSingleton(provider => new TrayMenuFactory(
            provider.GetRequiredService<UsageRefreshService>(),
            provider.GetRequiredService<IAccountStore>(),
            () => provider.GetRequiredService<WindowsTrayService>().OpenDetails(),
            () => desktop.Shutdown()));
        services.AddSingleton<WindowsTrayService>();

        return services.BuildServiceProvider();
    }
}
