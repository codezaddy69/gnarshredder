using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GnarShredder.Models;
using GnarShredder.Services;

namespace GnarShredder.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private string _selectedTab = "Chat";
    private AppConfig _config = new AppConfig();
    private string _inputText = string.Empty;
    private bool _isProcessing;
    private CancellationTokenSource? _currentOperationCts;

    // Status bar properties
    private string _currentSessionId = string.Empty;
    private int _totalTokens = 0;
    private int _tokenLimit = 400000;
    private double _totalCost = 0.0;

    public ObservableCollection<ChatMessage> ChatMessages { get; } = new();
    public ObservableCollection<ProjectFile> ProjectFiles { get; } = new();

    public string InputText
    {
        get => _inputText;
        set
        {
            if (_inputText != value)
            {
                _inputText = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        set
        {
            if (_isProcessing != value)
            {
                _isProcessing = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public AppConfig Config
    {
        get => _config;
        set { _config = value; OnPropertyChanged(); }
    }

    public string CurrentPath
    {
        get => Config.ProjectDirectory;
        set
        {
            Config.ProjectDirectory = value;
            OnPropertyChanged();
            LoadProjectFiles();
        }
    }

    public string SelectedTab
    {
        get => _selectedTab;
        set { _selectedTab = value; OnPropertyChanged(); }
    }

    // Status bar properties
    public string CurrentSessionId
    {
        get => _currentSessionId;
        set
        {
            if (_currentSessionId != value)
            {
                _currentSessionId = value;
                OnPropertyChanged();
            }
        }
    }

    public string TokenCountDisplay => $"{_totalTokens}/{_tokenLimit / 1000}k Tokens";

    public string ActiveEngineDisplay =>
        $"{_config.SelectedEngine}: {_dualCliManager.ActiveModel}";

    public string CostDisplay => $"Cost: ${_totalCost:F4}";

    public double Temperature
    {
        get => _config.Temperature;
        set
        {
            if (value >= 0 && value <= 1.0)
            {
                _config.Temperature = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Config));
            }
        }
    }

    public ICommand SelectTabCommand { get; }
    public ICommand SendMessageCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand SaveConfigCommand { get; }
    public ICommand ClearChatCommand { get; }
    public ICommand CompactChatCommand { get; }

    private CliService _cliService;
    private DualCliManager _dualCliManager;

    public MainViewModel(AppConfig? config = null)
    {
        _config = config ?? AppConfig.Load();
        _dualCliManager = new DualCliManager(_config);
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat, _dualCliManager.IsOpencodeActive);
        _config.PropertyChanged += (s, e) => UpdateCliService();
        SelectTabCommand = new RelayCommand<string>(SelectTab);
        SendMessageCommand = new RelayCommand(SendMessage, () => !string.IsNullOrWhiteSpace(InputText));
        CancelCommand = new RelayCommand(CancelOperation, () => IsProcessing);
        SaveConfigCommand = new RelayCommand(SaveConfig);
        ClearChatCommand = new RelayCommand(ClearChat);
        CompactChatCommand = new RelayCommand(CompactChat, () => ChatMessages.Count >= 5);
    }

    private void UpdateCliService()
    {
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat, _dualCliManager.IsOpencodeActive);
        OnPropertyChanged(nameof(ActiveEngineDisplay));
    }

    public DualCliManager DualCliManager => _dualCliManager;

    public void SaveConfigAsync()
    {
        _config.Save();
        OnPropertyChanged(nameof(Config));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void SelectTab(string tab)
    {
        SelectedTab = tab ?? "Chat";
        OnPropertyChanged(nameof(SelectedTab));
    }

#pragma warning disable CS4014
    public void SaveConfig()
    {
        Config.Save();
    }
#pragma warning restore CS4014

    private async void SendMessage()
    {
        if (string.IsNullOrWhiteSpace(InputText))
        {
            return;
        }

        // Cancel any in-flight operation
        _currentOperationCts?.Cancel();
        _currentOperationCts?.Dispose();
        _currentOperationCts = new CancellationTokenSource();

        var userMessage = new ChatMessage
        {
            Role = "User",
            Content = InputText
        };

        ChatMessages.Add(userMessage);
        InputText = string.Empty;
        IsProcessing = true;

        try
        {
            var response = await _cliService.ExecutePromptAsync(
                userMessage.Content,
                Config.ProjectDirectory,
                streamEvent =>
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        var lastMessage = ChatMessages.LastOrDefault();
                        if (lastMessage != null && lastMessage.Role == "Assistant")
                        {
                            lastMessage.Content += streamEvent;
                            lastMessage.IsStreaming = true;
                        }
                        else
                        {
                            ChatMessages.Add(new ChatMessage
                            {
                                Role = "Assistant",
                                Content = streamEvent,
                                IsStreaming = true
                            });
                        }

                        var index = ChatMessages.Count - 1;
                        OnPropertyChanged(nameof(ChatMessages));
                    });
                },
                _currentOperationCts.Token);

            if (response != null)
            {
                var lastMessage = ChatMessages.LastOrDefault();
                if (lastMessage != null && lastMessage.Role == "Assistant")
                {
                    lastMessage.Content = response.Content;
                    lastMessage.IsStreaming = false;
                    lastMessage.IsError = response.IsError;
                }
                else
                {
                    ChatMessages.Add(response);
                }

                // Update metadata from response
                if (!string.IsNullOrEmpty(response.SessionId))
                {
                    CurrentSessionId = response.SessionId;
                }

                if (response.TokenCount.HasValue)
                {
                    _totalTokens += response.TokenCount.Value;
                    OnPropertyChanged(nameof(TokenCountDisplay));
                }

                if (response.Cost.HasValue)
                {
                    _totalCost += response.Cost.Value;
                    OnPropertyChanged(nameof(CostDisplay));
                }

                OnPropertyChanged(nameof(ChatMessages));
            }
        }
        catch (OperationCanceledException)
        {
            // User cancelled or timeout - just log it
            AppConfig.Log("Operation cancelled");
        }
        catch (Exception ex)
        {
            ChatMessages.Add(new ChatMessage
            {
                Role = "System",
                Content = $"Error: {ex.Message}",
                IsError = true
            });
            OnPropertyChanged(nameof(ChatMessages));
        }
        finally
        {
            IsProcessing = false;
            _currentOperationCts?.Dispose();
            _currentOperationCts = null;
        }
    }

    private void CancelOperation()
    {
        _currentOperationCts?.Cancel();
    }

    private void ClearChat()
    {
        var result = MessageBox.Show(
            "Clear entire chat history?",
            "Confirm Clear",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
        {
            ChatMessages.Clear();
            _totalTokens = 0;
            _totalCost = 0.0;
            _currentSessionId = string.Empty;
            OnPropertyChanged(nameof(TokenCountDisplay));
            OnPropertyChanged(nameof(CostDisplay));
            OnPropertyChanged(nameof(CurrentSessionId));
        }
    }

    private async void CompactChat()
    {
        if (ChatMessages.Count < 5)
        {
            MessageBox.Show("Not enough messages to compact (minimum 5 required).", "Cannot Compact", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            "Compact chat history using AI summarization? This will replace all messages with a summary.",
            "Confirm Compact",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        IsProcessing = true;

        try
        {
            // Build summary prompt
            var chatHistory = string.Join("\n\n",
                ChatMessages.Select(m => $"{m.Role}: {m.Content}"));

            var summaryPrompt = $@"Summarize this chat conversation, keeping only the essential context for the current task. Identify what the user is trying to accomplish and provide a concise summary:

{chatHistory}

Provide a summary in this format:
TASK: [current task description]
CONTEXT: [essential background]
RECENT: [last 2-3 exchanges]";

            var summary = await _cliService.ExecutePromptAsync(
                summaryPrompt,
                Config.ProjectDirectory,
                null,
                CancellationToken.None);

            // Replace all messages with summary
            var oldCount = ChatMessages.Count;
            ChatMessages.Clear();

            ChatMessages.Add(new ChatMessage
            {
                Role = "System",
                Content = $"[Chat compacted from {oldCount} messages]\n\n{summary.Content}",
                Timestamp = DateTime.UtcNow
            });

            // Reset counters (since we compressed)
            _totalTokens = 0;
            _totalCost = 0.0;
            OnPropertyChanged(nameof(TokenCountDisplay));
            OnPropertyChanged(nameof(CostDisplay));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error compacting chat: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsProcessing = false;
        }
    }

    private void LoadProjectFiles()
    {
        ProjectFiles.Clear();

        if (string.IsNullOrEmpty(Config.ProjectDirectory))
        {
            return;
        }

        try
        {
            var directoryInfo = new DirectoryInfo(Config.ProjectDirectory);

            foreach (var directory in directoryInfo.GetDirectories())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = directory.Name,
                    FullPath = directory.FullName,
                    IsDirectory = true,
                    LastModified = directory.LastWriteTimeUtc,
                    Type = GetFileType(directory.Extension)
                });
            }

            foreach (var file in directoryInfo.GetFiles())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = file.Name,
                    FullPath = file.FullName,
                    Extension = file.Extension,
                    Size = file.Length,
                    LastModified = file.LastWriteTimeUtc,
                    IsDirectory = false,
                    Type = GetFileType(file.Extension)
                });
            }
        }
        catch (Exception ex)
        {
            ChatMessages.Add(new ChatMessage
            {
                Role = "System",
                Content = $"Error loading project files: {ex.Message}",
                IsError = true
            });
        }
    }

    private static FileType GetFileType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".cs" => FileType.Code,
            ".xaml" => FileType.Code,
            ".csproj" => FileType.Config,
            ".md" => FileType.Markdown,
            ".json" => FileType.Config,
            ".yaml" or ".yml" => FileType.Config,
            ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" => FileType.Image,
            _ => FileType.Other
        };
    }
}
