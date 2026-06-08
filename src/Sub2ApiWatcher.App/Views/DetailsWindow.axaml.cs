using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Sub2ApiWatcher.App.ViewModels;

namespace Sub2ApiWatcher.App.Views;

public partial class DetailsWindow : Window
{
    private string? _resizingColumn;
    private double _resizeStartX;
    private double _resizeStartWidth;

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

    private void ColumnResizer_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Avalonia.Controls.Control control || DataContext is not DetailsViewModel viewModel)
        {
            return;
        }

        var column = control.Tag?.ToString();
        if (string.IsNullOrWhiteSpace(column))
        {
            return;
        }

        _resizingColumn = column;
        _resizeStartX = e.GetPosition(this).X;
        _resizeStartWidth = viewModel.GetResizableColumnWidth(column);
        e.Pointer.Capture(control);
        e.Handled = true;
    }

    private void ColumnResizer_OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_resizingColumn is null || DataContext is not DetailsViewModel viewModel)
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            EndColumnResize(e.Pointer);
            return;
        }

        var delta = point.Position.X - _resizeStartX;
        viewModel.SetResizableColumnWidth(_resizingColumn, _resizeStartWidth + delta);
        e.Handled = true;
    }

    private void ColumnResizer_OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        EndColumnResize(e.Pointer);
        e.Handled = true;
    }

    private void EndColumnResize(IPointer pointer)
    {
        _resizingColumn = null;
        pointer.Capture(null);
    }
}
