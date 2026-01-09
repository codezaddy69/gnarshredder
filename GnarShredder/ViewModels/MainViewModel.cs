using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.Models.Console;
using GnarShredder.Services;
using GnarShredder.ViewModels.Console;
using GnarShredder.Services.CLI;
using GnarShredder.Services.Shell;
using GnarShredder.Services.Logging;
using GnarShredder.ViewModels.Chat;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private string _selectedTab = "Chat";
    private AppConfig _config = new AppConfig();


    public ObservableCollection<ProjectFile> ProjectFiles { get; } = new();
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1811:AvoidUncalledPrivateCode", Justification = "Assigned in constructor")]
    public ProjectViewModel? ProjectViewModel { get; }
    private OptionsViewModel? _optionsViewModel;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1811:AvoidUncalledPrivateCode", Justification = "Assigned in constructor")]
    public OptionsViewModel? OptionsViewModel
    {
        get
        {
            System.Console.WriteLine($"[DEBUG] MainViewModel.OptionsViewModel getter called: {_optionsViewModel != null}");
            return _optionsViewModel;
        }
        set => _optionsViewModel = value;
    }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1811:AvoidUncalledPrivateCode", Justification = "Assigned in constructor")]
    public HistoryViewModel? HistoryViewModel { get; }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1811:AvoidUncalledPrivateCode", Justification = "Assigned in constructor")]
    public ChatViewModel? ChatViewModel { get; }
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Performance", "CA1811:AvoidUncalledPrivateCode", Justification = "Assigned in constructor")]
    public ConsoleViewModel? ConsoleViewModel { get; }
    public ObservableCollection<ConsoleLogEntry> ConsoleLog { get; } = new();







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
        set
        {
            if (_selectedTab != value)
            {
                System.Console.WriteLine($"[DEBUG] MainViewModel.SelectedTab changing from '{_selectedTab}' to '{value}'");
                _selectedTab = value;
                OnPropertyChanged();
            }
        }
    }



    public string ActiveEngineDisplay =>
        $"{_config.SelectedEngine}: {_dualCliManager.ActiveModel}";

    public string ActiveSessionDisplay =>
        _dualCliManager.IsGeminiActive ?
            (!string.IsNullOrEmpty(_config.CurrentGeminiSessionId) ? $"Session: {_config.CurrentGeminiSessionId}" : "Session: None") :
            (!string.IsNullOrEmpty(_config.SessionId) ? $"Session: {_config.SessionId}" : "Session: None");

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
    public ICommand SaveConfigCommand { get; }
    public ICommand CopyAllChatCommand { get; }

    private CliService _cliService;
    private DualCliManager _dualCliManager;
    private BackgroundShellManager _shellManager;
    private ConsoleLogger _consoleLogger;
    private BackgroundTaskService _backgroundTaskService;
    private Services.HistoryService _historyService;

    public MainViewModel(AppConfig? config = null)
    {
        _config = config ?? AppConfig.Load();
        // Note: Session IDs are no longer cleared on startup
        // They will be set by CLI providers during operation
        ProjectViewModel = new ProjectViewModel(_config);
        System.Console.WriteLine($"[DEBUG] MainViewModel created ProjectViewModel: {ProjectViewModel != null}");
        _dualCliManager = new DualCliManager(_config);
        _backgroundTaskService = new BackgroundTaskService();
        _backgroundTaskService.Start();
        _historyService = new HistoryService();

        // Initialize console services first
        _consoleLogger = new ConsoleLogger(ConsoleLog);
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat, _dualCliManager.IsOpencodeActive, _consoleLogger, _config);
        _shellManager = new BackgroundShellManager(entry => _consoleLogger.LogEntry(entry), _config.ProjectDirectory);

        System.Console.WriteLine($"[DEBUG] MainViewModel creating OptionsViewModel with config.ProjectDirectory: '{_config.ProjectDirectory}'");
        OptionsViewModel = new OptionsViewModel(_config);
        System.Console.WriteLine($"[DEBUG] MainViewModel OptionsViewModel assigned: {OptionsViewModel != null}");
        HistoryViewModel = new HistoryViewModel(this);
        ConsoleViewModel = new ConsoleViewModel(_shellManager, _consoleLogger, ConsoleLog, _historyService, _config);
        OnPropertyChanged(nameof(ConsoleViewModel));
        System.Console.WriteLine($"[DEBUG] Creating ChatViewModel");
        ChatViewModel = new ChatViewModel(_cliService, _config, _dualCliManager, _backgroundTaskService, _historyService, _consoleLogger);
        System.Console.WriteLine($"[DEBUG] ChatViewModel created: {ChatViewModel != null}");

        _config.PropertyChanged += (s, e) =>
        {
            System.Console.WriteLine($"[DEBUG] MainViewModel config PropertyChanged: {e.PropertyName}");
            UpdateCliService();

            // Notify when session IDs change to update status bar
            if (e.PropertyName == nameof(AppConfig.CurrentGeminiSessionId) ||
                e.PropertyName == nameof(AppConfig.SessionId))
            {
                OnPropertyChanged(nameof(ActiveSessionDisplay));
            }

            // Update shell manager working directory if project directory changed
            if (e.PropertyName == nameof(AppConfig.ProjectDirectory))
            {
                System.Console.WriteLine($"[DEBUG] Updating shell manager working directory to: {_config.ProjectDirectory}");
                _shellManager = new BackgroundShellManager(entry => _consoleLogger.LogEntry(entry), _config.ProjectDirectory);
            }

            System.Console.WriteLine($"[DEBUG] Auto-saving config after property change");
            _config.Save(); // Auto-save on any config change
        };

        SelectTabCommand = new RelayCommand<string>(SelectTab);
        SaveConfigCommand = new RelayCommand(SaveConfig);
        CopyAllChatCommand = new RelayCommand(CopyAllChat);
    }

    private void UpdateCliService()
    {
        _cliService = new CliService(_dualCliManager.ActiveCliPath, _dualCliManager.ActiveModel, _config.OutputFormat, _dualCliManager.IsOpencodeActive, _consoleLogger, _config);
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
        System.Console.WriteLine($"[DEBUG] SelectTab called with '{tab}', current SelectedTab: '{SelectedTab}'");
        SelectedTab = tab ?? "Chat";
        OnPropertyChanged(nameof(SelectedTab));
        System.Console.WriteLine($"[DEBUG] SelectedTab set to '{SelectedTab}'");
    }

#pragma warning disable CS4014
    public void SaveConfig()
    {
        Config.Save();
    }
#pragma warning restore CS4014

    private void CopyAllChat()
    {
        if (ChatViewModel?.ChatMessages == null || ChatViewModel.ChatMessages.Count == 0)
        {
            _consoleLogger.LogInfo("No chat messages to copy", LogSource.Chat);
            return;
        }

        var allText = string.Join("\n\n", ChatViewModel.ChatMessages.Select(m =>
            $"[{m.Timestamp:HH:mm:ss}] {m.Role}: {m.Content}"));

        try
        {
            System.Windows.Clipboard.SetText(allText);
            _consoleLogger.LogInfo("Chat copied to clipboard", LogSource.Chat);
        }
        catch (Exception ex)
        {
            _consoleLogger.LogError($"Failed to copy chat to clipboard: {ex.Message}", LogSource.Chat);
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
            _consoleLogger.LogError($"Error loading project files: {ex.Message}", LogSource.Project, ex.StackTrace);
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

    // Console commands







}
