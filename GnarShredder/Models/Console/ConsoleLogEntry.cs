using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GnarShredder.Models.Console;

public enum LogLevel
{
    Info,
    Warning,
    Error,
    Command,
    Output
}

public enum LogSource
{
    Chat,
    Manual,
    Project,
    System,
    AI,
    Tools,
    Other,
    ImageGen
}

public class ConsoleLogEntry : INotifyPropertyChanged
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public LogLevel Level { get; set; }
    public LogSource Source { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? Traceback { get; set; }
    public string? CommandText { get; set; }

    public string FormattedEntry =>
        $"[{Timestamp:HH:mm:ss}] [{Level}] [{Source}] {Content}" +
        (string.IsNullOrEmpty(Traceback) ? "" : $"\n  Traceback: {Traceback}");

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
