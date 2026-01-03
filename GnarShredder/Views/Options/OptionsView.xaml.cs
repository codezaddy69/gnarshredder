using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using Microsoft.Win32;

namespace GnarShredder.Views.Options;

public partial class OptionsView : UserControl
{
    public OptionsView()
    {
        InitializeComponent();
        Loaded += OptionsView_Loaded;
        DataContextChanged += OptionsView_DataContextChanged;
    }

    private void OptionsView_DataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs e)
    {
        System.Console.WriteLine($"[DEBUG] OptionsView DataContext changed from {e.OldValue?.GetType().Name} to {e.NewValue?.GetType().Name}");
    }

    private void OptionsView_Loaded(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine($"[DEBUG] OptionsView loaded, DataContext type: {DataContext?.GetType().Name}");

        // DataContext should be MainViewModel (inherited), get OptionsViewModel from it
        if (DataContext is ViewModels.MainViewModel mainVm)
        {
            System.Console.WriteLine($"[DEBUG] Got MainViewModel, setting DataContext to OptionsViewModel");
            DataContext = mainVm.OptionsViewModel;
        }

        if (DataContext is ViewModels.OptionsViewModel vm)
        {
            System.Console.WriteLine($"[DEBUG] OptionsView DataContext values:");
            System.Console.WriteLine($"  GeminiCliPath: '{vm.Config.GeminiCliPath}'");
            System.Console.WriteLine($"  OpencodeCliPath: '{vm.Config.OpencodeCliPath}'");
            System.Console.WriteLine($"  ProjectDirectory: '{vm.Config.ProjectDirectory}'");
            System.Console.WriteLine($"  SelectedEngine: '{vm.Config.SelectedEngine}'");
        }
        else
        {
            System.Console.WriteLine($"[DEBUG] OptionsView DataContext is not OptionsViewModel! Type: {DataContext?.GetType().Name}");
        }
    }

    private void OnBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine("[DEBUG] OptionsView.OnBrowseClick called");
        var dialog = new OpenFolderDialog
        {
            Title = "Select Project Directory"
        };

        if (dialog.ShowDialog() == true)
        {
            System.Console.WriteLine($"[DEBUG] User selected directory: {dialog.FolderName}");
            var viewModel = DataContext as ViewModels.OptionsViewModel;
            if (viewModel != null)
            {
                System.Console.WriteLine($"[DEBUG] Setting ProjectDirectory to: {dialog.FolderName}");
                viewModel.Config.ProjectDirectory = dialog.FolderName;
                System.Console.WriteLine($"[DEBUG] ProjectDirectory set, auto-save should trigger");
                // Auto-save handled by PropertyChanged in MainViewModel
            }
            else
            {
                System.Console.WriteLine($"[DEBUG] DataContext is not OptionsViewModel, it's: {DataContext?.GetType().Name}");
            }
        }
        else
        {
            System.Console.WriteLine("[DEBUG] User cancelled directory selection");
        }
    }

    // Test method to verify bindings work
    private void OnTestButtonClick(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine("[DEBUG] Test button clicked");
        var viewModel = DataContext as ViewModels.OptionsViewModel;
        if (viewModel != null)
        {
            System.Console.WriteLine($"[DEBUG] Current ProjectDirectory: '{viewModel.Config.ProjectDirectory}'");
            viewModel.Config.ProjectDirectory = @"C:\Test\Path";
            System.Console.WriteLine($"[DEBUG] Set ProjectDirectory to test value");
        }
    }

    private void OnGeminiCliBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine("[DEBUG] OptionsView.OnGeminiCliBrowseClick called");
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select gemini-cli Executable",
            Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            System.Console.WriteLine($"[DEBUG] User selected Gemini CLI: {dialog.FileName}");
            var viewModel = DataContext as ViewModels.OptionsViewModel;
            if (viewModel != null)
            {
                System.Console.WriteLine($"[DEBUG] Setting GeminiCliPath to: {dialog.FileName}");
                viewModel.Config.GeminiCliPath = dialog.FileName;
                System.Console.WriteLine($"[DEBUG] GeminiCliPath set, auto-save should trigger");
                // Auto-save handled by PropertyChanged in MainViewModel
            }
            else
            {
                System.Console.WriteLine($"[DEBUG] DataContext is not OptionsViewModel, it's: {DataContext?.GetType().Name}");
            }
        }
        else
        {
            System.Console.WriteLine("[DEBUG] User cancelled Gemini CLI selection");
        }
    }

    private void OnOpencodeCliBrowseClick(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine("[DEBUG] OptionsView.OnOpencodeCliBrowseClick called");
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select opencode-cli Executable",
            Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            System.Console.WriteLine($"[DEBUG] User selected OpenCode CLI: {dialog.FileName}");
            var viewModel = DataContext as ViewModels.OptionsViewModel;
            if (viewModel != null)
            {
                System.Console.WriteLine($"[DEBUG] Setting OpencodeCliPath to: {dialog.FileName}");
                viewModel.Config.OpencodeCliPath = dialog.FileName;
                System.Console.WriteLine($"[DEBUG] OpencodeCliPath set, auto-save should trigger");
                // Auto-save handled by PropertyChanged in MainViewModel
            }
            else
            {
                System.Console.WriteLine($"[DEBUG] DataContext is not OptionsViewModel, it's: {DataContext?.GetType().Name}");
            }
        }
        else
        {
            System.Console.WriteLine("[DEBUG] User cancelled OpenCode CLI selection");
        }
    }
}
