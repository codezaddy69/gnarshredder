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

        private readonly DispatcherTimer _chatDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300),
            IsEnabled = false
        };

        private readonly DispatcherTimer _geminiDebounceTimer = new DispatcherTimer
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
                _chatDebounceTimer.Stop();
                _chatDebounceTimer.IsEnabled = false;
                _geminiDebounceTimer.Stop();
                _geminiDebounceTimer.IsEnabled = false;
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
            _chatDebounceTimer.Tick += (s, e) =>
            {
                _chatDebounceTimer.Stop();
                try
                {
                    if (DataContext is ViewModels.OptionsViewModel vm)
                        vm.Config.NvidiaApiKey = ChatApiKeyBox.Password;
                }
                catch (Exception)
                {
                }
            };
            _geminiDebounceTimer.Tick += (s, e) =>
            {
                _geminiDebounceTimer.Stop();
                try
                {
                    if (DataContext is ViewModels.OptionsViewModel { ImageGenViewModel: not null } vm)
                        vm.ImageGenViewModel!.GeminiApiKey = GeminiApiKeyBox.Password;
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
                                ChatApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                                if (vm.ImageGenViewModel != null)
                                    GeminiApiKeyBox.Password = vm.ImageGenViewModel.GeminiApiKey ?? string.Empty;
                        }
                }
                else if (DataContext is ViewModels.OptionsViewModel)
                {
                        if (DataContext is ViewModels.OptionsViewModel vm)
                        {
                                ApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                                ChatApiKeyBox.Password = vm.Config.NvidiaApiKey ?? string.Empty;
                                if (vm.ImageGenViewModel != null)
                                    GeminiApiKeyBox.Password = vm.ImageGenViewModel.GeminiApiKey ?? string.Empty;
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

        private void OnBrowseImageGenOutputClick(object sender, System.Windows.RoutedEventArgs e)
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select folder for auto-saved images",
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var viewModel = DataContext as ViewModels.OptionsViewModel;
                if (viewModel != null)
                {
                    viewModel.Config.ImageGenOutputPath = dialog.SelectedPath;
                }
            }
        }

        private void OnApiKeyPasswordChanged(object sender, System.EventArgs e)
        {
                _debounceTimer.Stop();
                _debounceTimer.Start();
    }

        private void OnChatApiKeyPasswordChanged(object sender, System.EventArgs e)
        {
                _chatDebounceTimer.Stop();
                _chatDebounceTimer.Start();
    }

        private void OnGeminiApiKeyPasswordChanged(object sender, System.EventArgs e)
        {
                _geminiDebounceTimer.Stop();
                _geminiDebounceTimer.Start();
    }

}
