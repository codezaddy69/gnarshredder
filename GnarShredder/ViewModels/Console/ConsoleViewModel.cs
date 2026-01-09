using System.Collections.ObjectModel;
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

    public ObservableCollection<ConsoleLogEntry> ConsoleLog { get; }

    public AppConfig Config => _config;

    public string ConsoleInputText
    {
        get => _consoleInputText;
        set => SetProperty(ref _consoleInputText, value);
    }

    public ICommand RunCommandCommand { get; }
    public ICommand ClearConsoleCommand { get; }
    public ICommand SaveConsoleCommand { get; }

    private readonly AppConfig _config;

    public ConsoleViewModel(BackgroundShellManager shellManager, ConsoleLogger consoleLogger, ObservableCollection<ConsoleLogEntry> consoleLog, HistoryService historyService, AppConfig config)
    {
        System.Console.WriteLine("[DEBUG] ConsoleViewModel constructor called");
        _shellManager = shellManager;
        _consoleLogger = consoleLogger;
        ConsoleLog = consoleLog;
        _historyService = historyService;
        _config = config;

        RunCommandCommand = new RelayCommand(RunCommand, () => !string.IsNullOrWhiteSpace(ConsoleInputText));
        ClearConsoleCommand = new RelayCommand(ClearConsole);
        SaveConsoleCommand = new RelayCommand(SaveConsole);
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
        var result = System.Windows.MessageBox.Show(
            $"Run command: {command}?\n\nThis will execute the command in the shell.",
            "Confirm Command",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result != System.Windows.MessageBoxResult.Yes) return;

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
                System.Windows.MessageBox.Show($"Console output saved to {dialog.FileName}", "Saved", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Error saving console output: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }
}
