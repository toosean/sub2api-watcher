using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace Sub2ApiWatcher.App.Views;

public partial class SummaryPopupWindow : Window
{
    public SummaryPopupWindow()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void RefreshButton_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
    }

    private void RefreshButton_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        e.Handled = true;
    }
}
