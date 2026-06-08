using Avalonia.Controls;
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
}
