using System.Windows;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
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

            AppDomain.CurrentDomain.UnhandledException += (s, ev) => { };
            System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (s, ev) =>
            {
                ev.Handled = true;
            };
            TaskScheduler.UnobservedTaskException += (s, ev) =>
            {
                ev.SetObserved();
            };

            try
            {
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
                    catch (Exception)
                    {
                    }
                });
            }
            catch (Exception)
            {
                Shutdown();
            }
        }

    }
}
