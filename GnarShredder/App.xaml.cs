using System.Windows;
using GnarShredder.Startup;
using GnarShredder.Views.Dialogs;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using GnarShredder.Services.CLI;
using GnarShredder.Models.Console;
using GnarShredder.Services.Logging;
using GnarShredder.Models.Core;
using GnarShredder.Services;
using GnarShredder.ViewModels;

namespace GnarShredder
{
    public partial class App : System.Windows.Application
    {
protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Global exception handling – report everything to the console for debugging
            AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
            {
                var exc = ev.ExceptionObject as Exception;
                System.Console.WriteLine($"[FATAL] Unhandled exception: {exc?.Message}");
                if (exc != null) System.Console.WriteLine(exc.StackTrace);
            };
            System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (s, ev) =>
            {
                System.Console.WriteLine($"[FATAL] UI thread exception: {ev.Exception.Message}");
                System.Console.WriteLine(ev.Exception.StackTrace);
                ev.Handled = true;
            };
            TaskScheduler.UnobservedTaskException += (s, ev) =>
            {
                System.Console.WriteLine($"[FATAL] Unobserved task exception: {ev.Exception.Message}");
                System.Console.WriteLine(ev.Exception.StackTrace);
                ev.SetObserved();
            };

            // Show progress window while the host starts up
            var progressWindow = new StartupProgressWindow();
            progressWindow.Show();

            try
            {
                System.Console.WriteLine("[STARTUP] Loading AppConfig...");
                var loadedConfig = AppConfig.Load();
                System.Console.WriteLine($"[STARTUP] AppConfig loaded (Provider={loadedConfig.ProviderName}, Model={loadedConfig.NvidiaModel})");

                // Build a generic host – this gives us DI, HttpClientFactory, Options, etc.
                var host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                    .ConfigureAppConfiguration((ctx, cfg) =>
                    {
                        cfg.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                        cfg.AddEnvironmentVariables();
                    })
                    .ConfigureServices((ctx, services) =>
                    {
                        // Core config
                        services.AddSingleton<AppConfig>(sp => loadedConfig);
                        System.Console.WriteLine("[STARTUP] Registered AppConfig singleton");

                        // Logger – collection will be connected by MainViewModel at runtime
                        services.AddSingleton<ConsoleLogger>();
                        System.Console.WriteLine("[STARTUP] ConsoleLogger registered (collection set by MainViewModel)");

                        // HttpClientFactory
                        services.AddHttpClient();

                        // Bind strongly‑typed Nvidia settings
                        services.Configure<NvidiaSettings>(ctx.Configuration.GetSection("Nvidia"));

                        // Register the provider and the generic ICliProvider service
                        services.AddSingleton<NvidiaProvider>();
                        services.AddSingleton<ICliProvider>(sp => sp.GetRequiredService<NvidiaProvider>());
                        System.Console.WriteLine("[STARTUP] Registered NvidiaProvider");

                         // CliService wraps the provider
                         services.AddSingleton<CliService>();
   
                         // Register background and history services
                         services.AddSingleton<BackgroundTaskService>();
                         services.AddSingleton<HistoryService>();
   
                         // Register the main view model
                         services.AddTransient<MainViewModel>();
   
                         // MainWindow
                         services.AddTransient<MainWindow>();
                    })
                    .Build();

                System.Console.WriteLine("[STARTUP] Host built, starting...");
                await host.StartAsync();
                System.Console.WriteLine("[STARTUP] Host started");

                System.Console.WriteLine("[STARTUP] Resolving MainWindow...");
                var main = host.Services.GetRequiredService<MainWindow>();
                System.Console.WriteLine("[STARTUP] MainWindow resolved");

                progressWindow.Close();
                main.Show();
                System.Console.WriteLine("[STARTUP] Main window shown");

                // Warm up HTTP pipeline in background so first chat doesn't hit a cold connection
                System.Console.WriteLine("[STARTUP] Warming HTTP pipeline...");
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var provider = host.Services.GetRequiredService<ICliProvider>();
                        await provider.WarmupAsync();
                        System.Console.WriteLine("[STARTUP] HTTP pipeline warmed");
                    }
                    catch (Exception ex)
                    {
                        System.Console.WriteLine($"[STARTUP] HTTP warmup skipped: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                progressWindow.Close();
                // Log startup failure to console rather than a blocking dialog
                System.Console.WriteLine($"[ERROR] Startup failed: {ex.Message}");
                System.Console.WriteLine(ex.StackTrace);
                Shutdown();
            }
        }

    }
}
