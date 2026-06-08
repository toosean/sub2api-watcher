using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Sub2ApiWatcher.App.ViewModels;

namespace Sub2ApiWatcher.App.Views;

public partial class DetailsWindow : Window
{
    public DetailsWindow()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OpenConfigFile_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        (DataContext as DetailsViewModel)?.OpenConfigFile();
    }

    private void Quit_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }
}
