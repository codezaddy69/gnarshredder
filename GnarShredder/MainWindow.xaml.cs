using System.Windows;
using GnarShredder.Helpers.UI;
using GnarShredder.ViewModels;
using GnarShredder.Models.Core;

namespace GnarShredder;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(AppConfig? config = null)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(config);
        DataContext = _viewModel;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        GlassEffectHelper.ApplyGlassEffect(this);
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeWindow(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void CloseWindow(object sender, RoutedEventArgs e)
    {
        Close();
    }
}