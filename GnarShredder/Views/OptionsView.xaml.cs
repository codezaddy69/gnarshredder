using System.Windows.Controls;
using Microsoft.Win32;

namespace GnarShredder.Views;

public partial class OptionsView
{
    public OptionsView()
    {
        InitializeComponent();
    }

    private void OnBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Project Directory"
        };

        if (dialog.ShowDialog() == true)
        {
            var viewModel = DataContext as ViewModels.MainViewModel;
            if (viewModel != null)
            {
                viewModel.Config.ProjectDirectory = dialog.FolderName;
                viewModel.SaveConfig();
            }
        }
    }

    private void OnGeminiCliBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select gemini-cli Executable",
            Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            var viewModel = DataContext as ViewModels.MainViewModel;
            if (viewModel != null)
            {
                viewModel.Config.GeminiCliPath = dialog.FileName;
                viewModel.SaveConfig();
            }
        }
    }

    private void OnOpencodeCliBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select opencode-cli Executable",
            Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            var viewModel = DataContext as ViewModels.MainViewModel;
            if (viewModel != null)
            {
                viewModel.Config.OpencodeCliPath = dialog.FileName;
                viewModel.SaveConfig();
            }
        }
    }
}
