using System.Windows;
using GnarShredder.Helpers;
using GnarShredder.ViewModels;

namespace GnarShredder;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        GlassEffectHelper.ApplyGlassEffect(this);
        _viewModel.CurrentPath = AppDomain.CurrentDomain.BaseDirectory;
    }
}