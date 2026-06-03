using System.IO;
using System.Windows;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using GnarShredder.Services.CLI;
using GnarShredder.Models.Console;
using GnarShredder.Services.Logging;
using GnarShredder.Models.Core;
using GnarShredder.Services;
using GnarShredder.Services.Tools;
using GnarShredder.Services.Tools.FileTools;
using GnarShredder.Services.Caching;
using GnarShredder.Services.Metadata;
using GnarShredder.ViewModels;

namespace GnarShredder
{
    public partial class App : System.Windows.Application
    {
        private static readonly string CrashLogFolder = Path.Combine(AppContext.BaseDirectory, "Logs");

        private static string WriteCrashLog(string label, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(CrashLogFolder);
                var fileName = $"GnarShredder_crash_{DateTime.Now:yyyyMMdd_HHmmss}.log";
                var fullPath = Path.Combine(CrashLogFolder, fileName);
                File.AppendAllText(fullPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {label}: {ex.GetType().FullName}: {ex.Message}\n{ex.StackTrace}\n\n");
                return fullPath;
            }
            catch
            {
                return CrashLogFolder;
            }
        }

protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
            {
                var ex = ev.ExceptionObject as Exception;
                var logPath = WriteCrashLog("UnhandledDomain", ex ?? new Exception("Unknown"));
                System.Windows.MessageBox.Show(
                    $"An unexpected fatal error occurred:\n\n{ex?.GetType().Name}: {ex?.Message}\n\nDetails logged to {logPath}",
                    "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
            };
            System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (s, ev) =>
            {
                var ex = ev.Exception;
                var logPath = WriteCrashLog("DispatcherUnhandled", ex);
                System.Windows.MessageBox.Show(
                    $"An unexpected UI error occurred:\n\n{ex.GetType().Name}: {ex.Message}\n\nDetails logged to {logPath}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                ev.Handled = true;
            };
            TaskScheduler.UnobservedTaskException += (s, ev) =>
            {
                var ex = ev.Exception;
                var logPath = WriteCrashLog("UnobservedTask", ex);
                System.Windows.MessageBox.Show(
                    $"An unobserved task exception occurred:\n\n{ex.GetType().Name}: {ex.Message}\n\nDetails logged to {logPath}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                ev.SetObserved();
            };

            try
            {
                // -----------------------------------------------------------------
                // 1️⃣ Clean up old config from %APPDATA% if it exists – we now store the
                //    config file next to the project (current working directory).
                // -----------------------------------------------------------------
                var oldConfigDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GnarShredder");
                if (Directory.Exists(oldConfigDir))
                {
                    try
                    {
                        Directory.Delete(oldConfigDir, recursive: true);
                    }
                    catch
                    {
                        // Swallow any exception – we don't want a failure here to block the app.
                    }
                }

                var loadedConfig = AppConfig.Load();

                var host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                    .ConfigureAppConfiguration((ctx, cfg) =>
                    {
                        cfg.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                        cfg.AddEnvironmentVariables();
                    })
                    .ConfigureServices((ctx, services) =>
                    {
                        services.AddSingleton<AppConfig>(sp => loadedConfig);
                        services.AddSingleton<ConsoleLogger>();
                        services.AddHttpClient();
                        services.AddSingleton<NvidiaProvider>();
                        services.AddSingleton<ICliProvider>(sp => sp.GetRequiredService<NvidiaProvider>());
                        services.AddSingleton<CliService>();
                        services.AddSingleton<BackgroundTaskService>();
                        services.AddSingleton<HistoryService>();
                        services.AddSingleton<ToolRegistry>(sp =>
                        {
                            var config = sp.GetRequiredService<AppConfig>();
                            var logger = sp.GetRequiredService<ConsoleLogger>();
                            var tools = new ITool[]
                            {
                                new ReadFileTool(config, logger),
                                new ListDirectoryTool(config, logger),
                                new GrepSearchTool(config, logger),
                                new GlobSearchTool(config, logger),
                                new FindFileTool(config, logger)
                            };
                            return new ToolRegistry(tools, logger);
                        });
                        services.AddSingleton<DynamicSystemPromptBuilder>();
                        services.AddSingleton(ModelCache.Instance);
                        services.AddSingleton<IModelLoader, ModelLoader>();
                        services.AddTransient<MainViewModel>();
                        services.AddTransient<MainWindow>();
                    })
                    .Build();

                await host.StartAsync();
                var main = host.Services.GetRequiredService<MainWindow>();
                main.Show();

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var provider = host.Services.GetRequiredService<ICliProvider>();
                        await provider.WarmupAsync();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Warmup failed: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                var logPath = WriteCrashLog("FATAL", ex);
                System.Windows.MessageBox.Show(
                    $"A fatal startup error occurred and GnarShredder could not start.\n\n{ex.GetType().Name}: {ex.Message}\n\nDetails have been logged to {logPath}\n\n{ex.StackTrace}",
                    "GnarShredder - Startup Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);

                Shutdown();
            }
        }

    }
}
