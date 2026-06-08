using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using Sub2ApiWatcher.App.Storage;

namespace Sub2ApiWatcher.App.Services.Theme;

public sealed partial class AppThemeService : ObservableObject
{
    private readonly ISettingsStore _settingsStore;

    [ObservableProperty]
    private AppThemeMode currentMode = AppThemeMode.System;

    public AppThemeService(ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var settings = await _settingsStore.LoadAsync(cancellationToken);
        Apply(settings.ThemeMode);
    }

    public async Task SetThemeModeAsync(AppThemeMode mode, CancellationToken cancellationToken)
    {
        Apply(mode);
        var settings = await _settingsStore.LoadAsync(cancellationToken);
        await _settingsStore.SaveAsync(settings.WithThemeMode(mode), cancellationToken);
    }

    private void Apply(AppThemeMode mode)
    {
        CurrentMode = mode;
        if (Avalonia.Application.Current is null)
        {
            return;
        }

        Avalonia.Application.Current.RequestedThemeVariant = mode switch
        {
            AppThemeMode.Light => ThemeVariant.Light,
            AppThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
