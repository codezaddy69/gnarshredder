using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace GnarShredder.Models.Core;

public class ChatMessage : INotifyPropertyChanged
{
    private string _content = string.Empty;
    private bool _isStreaming;
    private string? _toolResult;
    private string? _toolFilePath;
    private bool _toolFilePathDirty = true;
    private string? _toolArguments;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Role { get; set; } = string.Empty;

    public string Content
    {
        get => _content;
        set
        {
            if (_content != value)
            {
                _content = value;
                OnPropertyChanged();
            }
        }
    }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public bool IsStreaming
    {
        get => _isStreaming;
        set
        {
            if (_isStreaming != value)
            {
                _isStreaming = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsError { get; set; }
    public bool IsThinking { get; set; }

    // Tool call tracking properties
    public bool IsToolCall { get; set; }
    public string? ToolName { get; set; }

    public string? ToolArguments
    {
        get => _toolArguments;
        set
        {
            if (_toolArguments != value)
            {
                _toolArguments = value;
                _toolFilePathDirty = true;
                OnPropertyChanged();
            }
        }
    }

    public string? ToolCallId { get; set; }

    public string? ToolResult
    {
        get => _toolResult;
        set
        {
            if (_toolResult != value)
            {
                _toolResult = value;
                OnPropertyChanged();
            }
        }
    }

    public DateTime? ToolCompletedAt { get; set; }

    public string? ToolFilePath
    {
        get
        {
            if (_toolFilePathDirty)
            {
                _toolFilePath = ComputeToolFilePath();
                _toolFilePathDirty = false;
            }
            return _toolFilePath;
        }
    }

    private string? ComputeToolFilePath()
    {
        if (string.IsNullOrWhiteSpace(_toolArguments)) return null;
        try
        {
            using var doc = JsonDocument.Parse(_toolArguments);
            return doc.RootElement.TryGetProperty("path", out var p) ? p.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    // Metadata properties for status bar display
    public string? SessionId { get; set; }
    public string? MessageId { get; set; }
    public int? TokenCount { get; set; }
    public double? Cost { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
