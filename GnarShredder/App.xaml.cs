using System.Windows;
using GnarShredder.Startup;
using GnarShredder.Views.Dialogs;

namespace GnarShredder
{
    public partial class App : System.Windows.Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Show progress window
            var progressWindow = new StartupProgressWindow();
            progressWindow.Show();

            try
            {
                // Run startup coordination asynchronously
                var coordinator = new StartupCoordinator(progressWindow);
                await coordinator.EnsureAsync();

                // Create main window with loaded config
                var main = new MainWindow(coordinator.LoadedConfig);

                // Close progress window and show main window
                progressWindow.Close();
                main.Show();
            }
            catch (Exception ex)
            {
                progressWindow.Close();
                System.Windows.MessageBox.Show($"Startup failed: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                Shutdown();
            }
        }
    }
}
