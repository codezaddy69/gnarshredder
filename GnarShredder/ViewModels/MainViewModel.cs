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

    public ICommand SelectTabCommand { get; }
    public ICommand SendMessageCommand { get; }
    public ICommand SaveConfigCommand { get; }

    private CliService _cliService;
    private DualCliManager _dualCliManager;

    public MainViewModel(AppConfig? config = null)
    {
        _config = config ?? AppConfig.Load();
        _dualCliManager = new DualCliManager(_config);
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat);
        _config.PropertyChanged += (s, e) => UpdateCliService();
        SelectTabCommand = new RelayCommand<string>(SelectTab);
        SendMessageCommand = new RelayCommand(SendMessage, () => !IsProcessing && !string.IsNullOrWhiteSpace(InputText));
        SaveConfigCommand = new RelayCommand(SaveConfig);
    }

    private void UpdateCliService()
    {
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat);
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
                });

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

                OnPropertyChanged(nameof(ChatMessages));
            }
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
