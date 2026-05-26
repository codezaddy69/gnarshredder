using System.Windows;
using System.Windows.Forms;
using GnarShredder.Helpers.UI;
using GnarShredder.ViewModels;
using GnarShredder.Models.Core;

namespace GnarShredder;

public partial class MainWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
        Closed += (_, _) => _viewModel.Dispose();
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

    private void OnSelectProjectFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new FolderBrowserDialog
        {
            Description = "Select Current Project Folder",
            ShowNewFolderButton = true
        };

        System.Windows.Forms.DialogResult result = dialog.ShowDialog();
        if (result == System.Windows.Forms.DialogResult.OK)
        {
            _viewModel.CurrentPath = dialog.SelectedPath;
            System.Console.WriteLine($"[INFO] Project folder set to: {dialog.SelectedPath}");
        }
    }
}