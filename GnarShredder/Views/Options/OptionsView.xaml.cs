using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using System.Windows.Forms;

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

private async void OptionsView_Loaded(object sender, System.Windows.RoutedEventArgs e)
{
        System.Console.WriteLine($"[DEBUG] OptionsView loaded, DataContext type: {DataContext?.GetType().Name}");

        // DataContext should be MainViewModel (inherited), get OptionsViewModel from it
if (DataContext is ViewModels.MainViewModel mainVm)
            {
                System.Console.WriteLine($"[DEBUG] Got MainViewModel, setting DataContext to OptionsViewModel");
                DataContext = mainVm.OptionsViewModel;
                // Load NVIDIA models after DataContext is ready
                var vm = DataContext as ViewModels.OptionsViewModel;
                try { vm?.RefreshModelsAsync(); } catch (Exception ex) { System.Console.WriteLine($"[ERROR] RefreshModelsAsync failed: {ex.Message}"); } // fire‑and‑forget
                // Populate API key in PasswordBox if present
                if (vm != null)
                {
                    ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                }
            }
            else if (DataContext is ViewModels.OptionsViewModel)
            {
                // Already set correctly
var vm = DataContext as ViewModels.OptionsViewModel;
try { vm?.RefreshModelsAsync(); } catch (Exception ex) { System.Console.WriteLine($"[ERROR] RefreshModelsAsync failed: {ex.Message}"); }
                if (vm != null)
                {
                    ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                }
            }
            else
            {
                System.Console.WriteLine($"[DEBUG] OptionsView DataContext is not OptionsViewModel! Type: {DataContext?.GetType().Name}");
            }
    }

private void OnBrowseClick(object sender, System.Windows.RoutedEventArgs e)
        {
            // Existing Browse button – keep behavior

        System.Console.WriteLine("[DEBUG] OptionsView.OnBrowseClick called");
        var dialog = new FolderBrowserDialog
        {
            Description = "Select Project Directory",
            ShowNewFolderButton = true
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            System.Console.WriteLine($"[DEBUG] User selected directory: {dialog.SelectedPath}");
            var viewModel = DataContext as ViewModels.OptionsViewModel;
            if (viewModel != null)
            {
                System.Console.WriteLine($"[DEBUG] Setting ProjectDirectory to: {dialog.SelectedPath}");
                viewModel.Config.ProjectDirectory = dialog.SelectedPath;
                System.Console.WriteLine($"[DEBUG] ProjectDirectory set, auto-save should trigger");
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

    private void OnSelectProjectFolderClick(object sender, System.Windows.RoutedEventArgs e)
    {
        System.Console.WriteLine("[DEBUG] OptionsView.OnSelectProjectFolderClick called");
        var dialog = new FolderBrowserDialog
        {
            Description = "Select Project Directory (ellipsis button)",
            ShowNewFolderButton = true
        };
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            System.Console.WriteLine($"[DEBUG] User selected project folder via ellipsis: {dialog.SelectedPath}");
            var viewModel = DataContext as ViewModels.OptionsViewModel;
            if (viewModel != null)
            {
                viewModel.Config.ProjectDirectory = dialog.SelectedPath;
                System.Console.WriteLine($"[DEBUG] ProjectDirectory set to: {dialog.SelectedPath}");
            }
            else
            {
                System.Console.WriteLine($"[DEBUG] DataContext not OptionsViewModel: {DataContext?.GetType().Name}");
            }
        }
        else
        {
            System.Console.WriteLine("[DEBUG] User cancelled ellipsis folder selection");
        }
    }

    private void OnSaveApiKeyClick(object sender, System.Windows.RoutedEventArgs e)
    {
        var viewModel = DataContext as ViewModels.OptionsViewModel;
        if (viewModel != null)
        {
            // PasswordBox named ApiKeyBox defined in XAML
            viewModel.Config.NvidiaApiKey = ApiKeyBox.Password;
            System.Console.WriteLine("[DEBUG] NVIDIA API key saved to config");
        }
        else
        {
            System.Console.WriteLine($"[DEBUG] DataContext is not OptionsViewModel, it's: {DataContext?.GetType().Name}");
        }
    }

    private void OnApiKeyPasswordChanged(object sender, System.EventArgs e)
    {
        var viewModel = DataContext as ViewModels.OptionsViewModel;
        if (viewModel != null)
        {
            viewModel.Config.NvidiaApiKey = ApiKeyBox.Password;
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
}
