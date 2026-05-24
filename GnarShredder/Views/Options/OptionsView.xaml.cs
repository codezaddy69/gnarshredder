using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using UserControl = System.Windows.Controls.UserControl;
using System.Windows.Forms;

namespace GnarShredder.Views.Options;

    public partial class OptionsView : UserControl
    {
        private readonly DispatcherTimer _debounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300),
            IsEnabled = false
        };

        public OptionsView()
        {
            InitializeComponent();
            Loaded += OptionsView_Loaded;
            Unloaded += (s, e) => _debounceTimer.Stop();
            DataContextChanged += OptionsView_DataContextChanged;
            _debounceTimer.Tick += (s, e) =>
            {
                _debounceTimer.Stop();
                try
                {
                    if (DataContext is ViewModels.OptionsViewModel vm)
                        vm.Config.NvidiaApiKey = ApiKeyBox.Password;
                }
                catch (Exception ex)
                {
                    System.Console.WriteLine($"[ERROR] Failed to save API key: {ex.Message}");
                }
            };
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
                        // Populate API key in PasswordBox if present (model refresh is handled by MainViewModel.SelectTab)
                        if (DataContext is ViewModels.OptionsViewModel vm)
                        {
                                ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                        }
                }
                else if (DataContext is ViewModels.OptionsViewModel)
                {
                        // Already set correctly — just populate PasswordBox
                        if (DataContext is ViewModels.OptionsViewModel vm)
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
                // Debounce: restart timer on every keystroke — writes to config only after 300ms of no typing
                _debounceTimer.Stop();
                _debounceTimer.Start();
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
