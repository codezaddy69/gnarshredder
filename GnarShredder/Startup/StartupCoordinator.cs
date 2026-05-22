using GnarShredder.Models.Core;
using GnarShredder.ViewModels;
using GnarShredder.Views.Dialogs;

namespace GnarShredder.Startup {
    public class StartupCoordinator
    {
        private System.Windows.Window? _owner;

        public AppConfig? LoadedConfig { get; private set; }

        public StartupCoordinator(System.Windows.Window? owner = null)
        {
            _owner = owner;
        }

        public async Task EnsureAsync()
        {
            const int maxRetries = 3;
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
// Load or initialize config. No external CLI detection needed for NVIDIA provider.
                     var cfg = await Task.Run(() => AppConfig.Load());

                     // Persist the config (best‑effort; objects implement Save)
                     await Task.Run(() => cfg.Save());

                    // Project picker on UI thread
                    var picker = new ProjectPickerDialog();
                    picker.Owner = _owner;
                    var result = picker.ShowDialog();
                    if (result == true && !string.IsNullOrWhiteSpace(picker.SelectedPath))
                    {
                        cfg.ProjectDirectory = picker.SelectedPath;
                        await Task.Run(() => cfg.Save());
                    }
                    else
                    {
                        // User canceled, perhaps throw or set default
                        throw new InvalidOperationException("Project directory selection canceled.");
                    }

                    // Store the loaded config for MainWindow
                    LoadedConfig = cfg;
                    return; // Success
                }
                catch (Exception ex)
                {
                    if (attempt == maxRetries)
                    {
                        throw new InvalidOperationException($"Startup failed after {maxRetries} attempts: {ex.Message}", ex);
                    }
                    // Wait before retry
                    await Task.Delay(1000 * attempt);
                }
            }
        }
    }
}
