using System;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Windows.Input;
using GnarShredder.Models;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Shell;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels.Console;

public class ConsoleViewModel : ViewModelBase
{
    private readonly BackgroundShellManager _shellManager;
    private readonly ConsoleLogger _consoleLogger;
    private readonly HistoryService _historyService;

    private string _consoleInputText = string.Empty;
    private string _apiStatus = "Checking...";
    private bool _isApiOnline = false;

    public ObservableCollection<ConsoleLogEntry> ConsoleLog { get; }

    public AppConfig Config => _config;

    public string ApiStatus
    {
        get => _apiStatus;
        set => SetProperty(ref _apiStatus, value);
    }

    public bool IsApiOnline
    {
        get => _isApiOnline;
        set
        {
            SetProperty(ref _isApiOnline, value);
            OnPropertyChanged(nameof(ApiStatusColor));
        }
    }

    public string ApiStatusColor => _isApiOnline ? "#00FF00" : "#FF4444";

    public string ConsoleInputText
    {
        get => _consoleInputText;
        set => SetProperty(ref _consoleInputText, value);
    }

    public ICommand RunCommandCommand { get; }
    public ICommand ClearConsoleCommand { get; }
    public ICommand SaveConsoleCommand { get; }
    public ICommand CheckApiStatusCommand { get; }

    private readonly AppConfig _config;

    public ConsoleViewModel(BackgroundShellManager shellManager, ConsoleLogger consoleLogger, ObservableCollection<ConsoleLogEntry> consoleLog, HistoryService historyService, AppConfig config)
    {
        try
        {
            _shellManager = shellManager ?? throw new ArgumentNullException(nameof(shellManager));
            _consoleLogger = consoleLogger ?? throw new ArgumentNullException(nameof(consoleLogger));
            ConsoleLog = consoleLog ?? throw new ArgumentNullException(nameof(consoleLog));
            _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
            _config = config ?? throw new ArgumentNullException(nameof(config));

            _consoleLogger.LogInfo("ConsoleViewModel initialized", LogSource.System);

            RunCommandCommand = new RelayCommand(RunCommand, () => !string.IsNullOrWhiteSpace(ConsoleInputText));
            ClearConsoleCommand = new RelayCommand(ClearConsole);
            SaveConsoleCommand = new RelayCommand(SaveConsole);
            CheckApiStatusCommand = new RelayCommand(() => _ = CheckApiStatusAsync());

            // Check API status on initialization
            _ = CheckApiStatusAsync();

            _consoleLogger.LogInfo("ConsoleViewModel: commands registered, API check started", LogSource.System);
        }
        catch (Exception ex)
        {
            consoleLogger?.LogError($"ConsoleViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
            throw;
        }
    }

    private async System.Threading.Tasks.Task CheckApiStatusAsync()
    {
        ApiStatus = "Checking...";
        IsApiOnline = false;

        if (string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
        {
            ApiStatus = "No API Key";
            _consoleLogger.LogWarning("[API] No API key configured", LogSource.System);
            return;
        }

        try
        {
            using var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_config.NvidiaApiKey}");
            httpClient.Timeout = TimeSpan.FromSeconds(10);

            var response = await httpClient.GetAsync($"{_config.NvidiaBaseUrl}/models");

            if (response.IsSuccessStatusCode)
            {
                ApiStatus = "Online";
                IsApiOnline = true;
                _consoleLogger.LogInfo($"[API] {_config.ProviderName} API is online (Status: {response.StatusCode})", LogSource.System);
            }
            else
            {
                ApiStatus = $"Offline ({(int)response.StatusCode})";
                IsApiOnline = false;
                _consoleLogger.LogWarning($"[API] {_config.ProviderName} API returned error: {(int)response.StatusCode}", LogSource.System);
            }
        }
        catch (Exception ex)
        {
            ApiStatus = "Offline (Error)";
            IsApiOnline = false;
            _consoleLogger.LogError($"[API] Failed to check API status: {ex.Message}", LogSource.System);
        }
    }

    private async void RunCommand()
    {
        var command = ConsoleInputText.Trim();
        if (string.IsNullOrEmpty(command)) return;

        // Handle platform-specific commands
        if (command.ToLower() == "clear" && Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            command = "cls";
        }

        _consoleLogger.LogInfo($"[DEBUG] ConsoleViewModel.RunCommand executing: '{command}'", LogSource.Manual);

        // Verification dialog
        _consoleLogger.LogInfo($"Executing command: {command}", LogSource.Manual);
            // Auto‑proceed without a dialog
            // var result = ... (removed confirmation)

        // Log command to file
        try
        {
            var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shell_commands.log");
            var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {command}{Environment.NewLine}";
            System.IO.File.AppendAllText(logPath, logEntry);
        }
        catch (Exception ex)
        {
            _consoleLogger.LogError($"Failed to log command to file: {ex.Message}", LogSource.Manual);
        }

        ConsoleInputText = string.Empty;

        // Run the command
        try
        {
            var cmdResult = await _shellManager.ExecuteCommandAsync(command, LogSource.Manual);

            // Log command output to console
            if (!string.IsNullOrEmpty(cmdResult.Output))
            {
                _consoleLogger.LogInfo($"Command output:\n{cmdResult.Output.Trim()}", LogSource.Manual);
            }

            // Log to history
            var shellCommand = new ShellCommand
            {
                Command = command,
                Output = cmdResult.Output,
ExitCode = cmdResult.ExitCode
};
            _historyService.LogShellCommand(shellCommand);
            _consoleLogger.LogInfo($"Command '{command}' completed (exit {cmdResult.ExitCode})", LogSource.Manual);
        }
        catch (Exception ex)
        {
            _consoleLogger.LogError($"Failed to run command '{command}': {ex.Message}", LogSource.Manual, ex.StackTrace);

            // Log failed command
            var shellCommand = new ShellCommand
            {
                Command = command,
                Output = ex.Message,
                ExitCode = -1
            };
            _historyService.LogShellCommand(shellCommand);
        }
    }

    private void ClearConsole()
    {
        ConsoleLog.Clear();
    }

    private void SaveConsole()
    {
        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Save Console Output",
                Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                FileName = $"console-output-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
            };

            if (dialog.ShowDialog() == true)
            {
                var content = string.Join(Environment.NewLine, ConsoleLog.Select(entry =>
                    $"[{entry.Timestamp:HH:mm:ss}] [{entry.Level}] [{entry.Source}] {entry.Content}"));
                System.IO.File.WriteAllText(dialog.FileName, content);
                _consoleLogger.LogInfo($"Console output saved to {dialog.FileName}", LogSource.System);
            }
        }
        catch (Exception ex)
        {
            _consoleLogger.LogError($"Error saving console output: {ex.Message}", LogSource.System);
        }
    }
}
