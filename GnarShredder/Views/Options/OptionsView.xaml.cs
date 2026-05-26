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
            Unloaded += (s, e) =>
            {
                _debounceTimer.Stop();
                _debounceTimer.IsEnabled = false;
            };
            _debounceTimer.Tick += (s, e) =>
            {
                _debounceTimer.Stop();
                try
                {
                    if (DataContext is ViewModels.OptionsViewModel vm)
                        vm.Config.NvidiaApiKey = ApiKeyBox.Password;
                }
                catch (Exception)
                {
                }
            };
        }

        private void OptionsView_Loaded(object sender, System.Windows.RoutedEventArgs e)
        {
                if (DataContext is ViewModels.MainViewModel mainVm)
                {
                        DataContext = mainVm.OptionsViewModel;
                        if (DataContext is ViewModels.OptionsViewModel vm)
                        {
                                ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                        }
                }
                else if (DataContext is ViewModels.OptionsViewModel)
                {
                        if (DataContext is ViewModels.OptionsViewModel vm)
                        {
                                ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                        }
                }
        }

private void OnBrowseClick(object sender, System.Windows.RoutedEventArgs e)
        {
            BrowseForProjectDirectory();
        }

        private void OnSelectProjectFolderClick(object sender, System.Windows.RoutedEventArgs e)
        {
            BrowseForProjectDirectory();
        }

        private void BrowseForProjectDirectory()
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select Project Directory",
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var viewModel = DataContext as ViewModels.OptionsViewModel;
                if (viewModel != null)
                {
                    viewModel.Config.ProjectDirectory = dialog.SelectedPath;
                }
            }
        }

    private void OnSaveApiKeyClick(object sender, System.Windows.RoutedEventArgs e)
    {
        var viewModel = DataContext as ViewModels.OptionsViewModel;
        if (viewModel != null)
        {
            viewModel.Config.NvidiaApiKey = ApiKeyBox.Password;
        }
    }

        private void OnApiKeyPasswordChanged(object sender, System.EventArgs e)
        {
                // Debounce: restart timer on every keystroke — writes to config only after 300ms of no typing
                _debounceTimer.Stop();
                _debounceTimer.Start();
    }

}
