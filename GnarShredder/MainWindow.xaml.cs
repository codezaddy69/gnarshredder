using System.Windows;
using GnarShredder.Helpers;
using GnarShredder.ViewModels;

namespace GnarShredder;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(Models.AppConfig? config = null)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(config);
        DataContext = _viewModel;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        GlassEffectHelper.ApplyGlassEffect(this);
    }
}