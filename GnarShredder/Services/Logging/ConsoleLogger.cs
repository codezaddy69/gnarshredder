using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using GnarShredder.Models.Console;

namespace GnarShredder.Services.Logging;

public class ConsoleLogger
{
    private ObservableCollection<ConsoleLogEntry> _logEntries;
    private readonly string _logFilePath;

    public ConsoleLogger(ObservableCollection<ConsoleLogEntry>? logEntries = null)
    {
        _logEntries = logEntries ?? new ObservableCollection<ConsoleLogEntry>();

        var appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GnarShredder"
        );

        Directory.CreateDirectory(appDataPath);

        _logFilePath = Path.Combine(appDataPath, "console.log");

        EnsureLogFileExists();
    }

    public void SetCollection(ObservableCollection<ConsoleLogEntry> collection)
    {
        _logEntries = collection ?? throw new ArgumentNullException(nameof(collection));
    }

    private void EnsureLogFileExists()
    {
        if (!File.Exists(_logFilePath))
        {
            File.WriteAllText(_logFilePath, $"=== GnarShredder Console Log ===\nCreated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\n");
        }
    }

    public void LogInfo(string content, LogSource source)
    {
        LogEntry(new ConsoleLogEntry
        {
            Level = LogLevel.Info,
            Source = source,
            Content = content
        });
    }

    public void LogError(string content, LogSource source, string? traceback = null)
    {
        LogEntry(new ConsoleLogEntry
        {
            Level = LogLevel.Error,
            Source = source,
            Content = content,
            Traceback = traceback
        });
    }

    public void LogWarning(string content, LogSource source, string? traceback = null)
    {
        LogEntry(new ConsoleLogEntry
        {
            Level = LogLevel.Warning,
            Source = source,
            Content = content,
            Traceback = traceback
        });
    }

    public void LogCommand(string command, LogSource source)
    {
        LogEntry(new ConsoleLogEntry
        {
            Level = LogLevel.Command,
            Source = source,
            Content = $"$ {command}",
            CommandText = command
        });
    }

    public void LogOutput(string output, LogSource source)
    {
        LogEntry(new ConsoleLogEntry
        {
            Level = LogLevel.Output,
            Source = source,
            Content = output
        });
    }

    public void LogEntry(ConsoleLogEntry entry)
    {
        if (entry == null) return;
        (System.Windows.Application.Current?.Dispatcher)?.Invoke(() => _logEntries.Add(entry));
        AppendToLogFile(entry);
    }

    private void AppendToLogFile(ConsoleLogEntry entry)
    {
        try
        {
            File.AppendAllText(_logFilePath, entry.FormattedEntry + Environment.NewLine);
        }
        catch (Exception ex)
        {
            (System.Windows.Application.Current?.Dispatcher)?.Invoke(() =>
            {
                _logEntries.Add(new ConsoleLogEntry
                {
                    Level = LogLevel.Error,
                    Source = LogSource.System,
                    Content = $"Failed to write to log file: {ex.Message}"
                });
            });
        }
    }

    public void SaveToFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        var content = string.Join(Environment.NewLine, _logEntries.Select(e => e.FormattedEntry));
        File.WriteAllText(filePath, content);
    }
}
