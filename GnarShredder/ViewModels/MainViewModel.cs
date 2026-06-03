using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.Models.Console;
using GnarShredder.Services.CLI;
using GnarShredder.Services.Metadata;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Shell;
using GnarShredder.Services;
using GnarShredder.ViewModels.Chat;
using GnarShredder.ViewModels.Console;
using GnarShredder.ViewModels.ImageGen;
using GnarShredder.Services.Tools;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels;

public class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private string _selectedTab = "Chat";
    private readonly AppConfig _config;
        private readonly IModelLoader _modelLoader;
    private readonly ICliProvider _cliProvider;
    private readonly ConsoleLogger _logger;
    private readonly BackgroundTaskService _backgroundTaskService;
    private readonly HistoryService _historyService;
    private BackgroundShellManager _shellManager;
    private readonly CliService _cliService;

    public ObservableCollection<ProjectFile> ProjectFiles { get; } = new();
    public ObservableCollection<ConsoleLogEntry> ConsoleLog { get; } = new();

    public ProjectViewModel? ProjectViewModel { get; }
    public OptionsViewModel? OptionsViewModel { get; }
    public HistoryViewModel? HistoryViewModel { get; }
    public ChatViewModel? ChatViewModel { get; }
    public ConsoleViewModel? ConsoleViewModel { get; }
    public ImageGenViewModel? ImageGenViewModel { get; }
    public ToolsViewModel? ToolsViewModel { get; }

    public AppConfig Config => _config;

    public string CurrentPath
    {
        get => _config.ProjectDirectory;
        set
        {
            _config.ProjectDirectory = value;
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
                _selectedTab = value;
                OnPropertyChanged();
            }
        }
    }

    public string ActiveEngineDisplay =>
        _selectedTab == "ImageGen"
            ? ImageGenViewModel?.SelectedModelOption?.DisplayName ?? _config.NvidiaImageGenModel
            : $"{_config.SelectedEngine}: {_config.NvidiaModel}";

    public ObservableCollection<string> HeaderModels { get; } = new();

    public string HeaderSelectedModel
    {
        get
        {
            if (_selectedTab == "ImageGen")
                return ImageGenViewModel?.SelectedModelOption?.DisplayName ?? "";
            return _config.NvidiaModel;
        }
        set
        {
            if (string.IsNullOrEmpty(value)) return;
            if (_selectedTab == "ImageGen" && ImageGenViewModel != null)
            {
                var match = ImageGenViewModel.ImageGenModels.FirstOrDefault(m => m.DisplayName == value || m.ModelId == value);
                if (match != null)
                    ImageGenViewModel.SelectedModelOption = match;
            }
            else
            {
                _config.NvidiaModel = value;
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActiveEngineDisplay));
        }
    }

    private void SyncHeaderModels()
    {
        HeaderModels.Clear();
        if (_selectedTab == "ImageGen" && ImageGenViewModel != null)
        {
            foreach (var m in ImageGenViewModel.ImageGenModels)
                HeaderModels.Add(m.DisplayName);
        }
        else
        {
            if (OptionsViewModel != null)
            {
                foreach (var m in OptionsViewModel.AvailableModels)
                    HeaderModels.Add(m);
            }
            // Always ensure the current model is in the list so ComboBox doesn't go blank
            if (!string.IsNullOrEmpty(_config.NvidiaModel) && !HeaderModels.Contains(_config.NvidiaModel))
            {
                HeaderModels.Insert(0, _config.NvidiaModel);
            }
        }
        OnPropertyChanged(nameof(HeaderSelectedModel));
    }

    public string ActiveSessionDisplay =>
        !string.IsNullOrWhiteSpace(_config.SessionId) ? $"Session: {_config.SessionId}" : "Session: None";

    public double Temperature
    {
        get => _config.Temperature;
        set
        {
            if (value >= 0 && value <= 1.0)
            {
                _config.Temperature = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsChatTab => _selectedTab == "Chat";
    public bool IsImageGenTab => _selectedTab == "ImageGen";

    public string ActiveTabTokenDisplay
    {
        get
        {
            switch (_selectedTab)
            {
                case "Chat":
                    return ChatViewModel?.TokenDisplay ?? "";
                case "ImageGen":
                    return ImageGenViewModel?.TokenDisplay ?? "";
                default:
                    return "";
            }
        }
    }

    public bool ActiveTabIsProcessing
    {
        get
        {
            switch (_selectedTab)
            {
                case "Chat":
                    return ChatViewModel?.IsProcessing ?? false;
                case "ImageGen":
                    return ImageGenViewModel?.IsGenerating ?? false;
                default:
                    return false;
            }
        }
    }

    public object ActiveTabProcessingContent
    {
        get
        {
            switch (_selectedTab)
            {
                case "Chat":
                    return ChatViewModel?.ProcessingContent ?? "🌀 Processing...";
                case "ImageGen":
                    return "🔄 Generating...";
                default:
                    return "";
            }
        }
    }

    public ICommand SelectTabCommand { get; }
    public ICommand CopyAllChatCommand { get; }
    public ICommand ClearChatCommand { get; }
    public ICommand CompactChatCommand { get; }

    public MainViewModel(AppConfig config, ICliProvider cliProvider, ConsoleLogger logger, BackgroundTaskService backgroundTaskService, HistoryService historyService, DynamicSystemPromptBuilder promptBuilder, ToolRegistry toolRegistry, IModelLoader modelLoader)
        {
            try
            {
                _config = config ?? throw new ArgumentNullException(nameof(config));
                _cliProvider = cliProvider ?? throw new ArgumentNullException(nameof(cliProvider));
                _logger = logger ?? throw new ArgumentNullException(nameof(logger));
                _backgroundTaskService = backgroundTaskService ?? throw new ArgumentNullException(nameof(backgroundTaskService));
                _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
                _modelLoader = modelLoader ?? throw new ArgumentNullException(nameof(modelLoader));

                _logger.LogInfo("MainViewModel: dependencies resolved", LogSource.System);

                // Start background task service
                _backgroundTaskService.Start();
                _logger.LogInfo("MainViewModel: background task service started", LogSource.System);

                // Build dependent services
                _cliService = new CliService(_cliProvider, _logger, _config);
                _logger.LogInfo("MainViewModel: CliService created", LogSource.System);

                _shellManager = new BackgroundShellManager(entry => _logger.LogEntry(entry), _config.ProjectDirectory);
                _logger.LogInfo($"MainViewModel: ShellManager created (dir: '{_config.ProjectDirectory}')", LogSource.System);

                // Initialize sub‑view‑models
                ProjectViewModel = new ProjectViewModel(_config);
                _logger.LogInfo("MainViewModel: ProjectViewModel created", LogSource.System);

                OptionsViewModel = new OptionsViewModel(_config, _logger, promptBuilder);
                _logger.LogInfo("MainViewModel: OptionsViewModel created", LogSource.System);

                // Trigger initial model load for the header model selector
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        await OptionsViewModel.RefreshModelsAsync();
                        _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => SyncHeaderModels());
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError($"Initial model load failed: {ex.Message}", LogSource.System);
                    }
                });

                HistoryViewModel = new HistoryViewModel(this, _historyService);
                _logger.LogInfo("MainViewModel: HistoryViewModel created", LogSource.System);

                // Connect logger to the shared ConsoleLog collection so UI sees all logs
                _logger.SetCollection(ConsoleLog);
                _logger.LogInfo("MainViewModel: logger connected to shared ConsoleLog", LogSource.System);

                ConsoleViewModel = new ConsoleViewModel(_shellManager, _logger, ConsoleLog, _historyService, _config);
                _logger.LogInfo("MainViewModel: ConsoleViewModel created", LogSource.System);

                ImageGenViewModel = new ImageGenViewModel(_config, _logger);
                _logger.LogInfo("MainViewModel: ImageGenViewModel created", LogSource.System);

                OptionsViewModel.ImageGenViewModel = ImageGenViewModel;
                _logger.LogInfo("MainViewModel: OptionsViewModel.ImageGenViewModel wired", LogSource.System);

                ToolsViewModel = new ToolsViewModel(_config, _logger, toolRegistry, promptBuilder);
                _logger.LogInfo("MainViewModel: ToolsViewModel created", LogSource.System);

                ChatViewModel = new ChatViewModel(_cliService, _config, promptBuilder, _backgroundTaskService, _historyService, _logger);
                _logger.LogInfo("MainViewModel: ChatViewModel created", LogSource.System);

                // Commands
                SelectTabCommand = new RelayCommand<string>(SelectTab);
                CopyAllChatCommand = new RelayCommand(CopyAllChat);
                ClearChatCommand = new RelayCommand(() => ChatViewModel?.ClearChatCommand.Execute(null));
                CompactChatCommand = new RelayCommand(() => ChatViewModel?.CompactChatCommand.Execute(null));
                _logger.LogInfo("MainViewModel: commands initialized", LogSource.System);

                // Refresh header when sub‑VM properties change
                ChatViewModel!.PropertyChanged += ChatViewModel_PropertyChanged;
                ImageGenViewModel!.PropertyChanged += ImageGenViewModel_PropertyChanged;
                _config.PropertyChanged += Config_PropertyChanged;
                _logger.LogInfo("MainViewModel: config change handler registered", LogSource.System);
                _logger.LogInfo("MainViewModel: initialization complete", LogSource.System);
            }
            catch (Exception ex)
            {
                logger?.LogError($"MainViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
                throw;
            }
    }

    private void RefreshTabHeader()
    {
        OnPropertyChanged(nameof(ActiveTabTokenDisplay));
        OnPropertyChanged(nameof(ActiveTabIsProcessing));
        OnPropertyChanged(nameof(ActiveTabProcessingContent));
        OnPropertyChanged(nameof(IsChatTab));
        OnPropertyChanged(nameof(IsImageGenTab));
    }

    private void SelectTab(string tab)
    {
        SelectedTab = tab ?? "Chat";
        RefreshTabHeader();
        SyncHeaderModels();

        // Refresh models when Options tab is opened
        if (tab == "Options" && OptionsViewModel != null)
        {
            _logger.LogInfo("Options tab opened, refreshing models", LogSource.System);
            OptionsViewModel.InitializeSelection();
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    await OptionsViewModel.RefreshModelsAsync();
                    _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => SyncHeaderModels());
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to refresh models: {ex.Message}", LogSource.System);
                }
            });
        }

        // Refresh history from disk when History tab is opened
        if (tab == "History" && HistoryViewModel != null)
        {
            _logger.LogInfo("History tab opened, reloading from disk", LogSource.System);
            HistoryViewModel.LoadHistory();
        }

        // Refresh image generation models when ImageGen tab is opened
        if (tab == "ImageGen" && ImageGenViewModel != null)
        {
            _logger.LogInfo("ImageGen tab opened, refreshing models", LogSource.System);
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    await ImageGenViewModel.DawnPatrol_RefreshModelsAsync();
                    _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => SyncHeaderModels());
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to refresh image generation models: {ex.Message}", LogSource.System);
                }
            });
        }
    }

    private void CopyAllChat()
    {
        if (ChatViewModel?.ChatMessages == null || ChatViewModel.ChatMessages.Count == 0)
        {
            _logger.LogInfo("No chat messages to copy", LogSource.Chat);
            return;
        }
        var allText = string.Join("\n\n", ChatViewModel.ChatMessages.Select(m => $"[{m.Timestamp:HH:mm:ss}] {m.Role}: {m.Content}"));
        try
        {
            System.Windows.Clipboard.SetText(allText);
            _logger.LogInfo("Chat copied to clipboard", LogSource.Chat);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to copy chat: {ex.Message}", LogSource.Chat);
        }
    }

    private void LoadProjectFiles()
    {
        ProjectFiles.Clear();
        if (string.IsNullOrEmpty(_config.ProjectDirectory))
            return;
        try
        {
            var dirInfo = new DirectoryInfo(_config.ProjectDirectory);
            foreach (var d in dirInfo.GetDirectories())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = d.Name,
                    FullPath = d.FullName,
                    IsDirectory = true,
                    LastModified = d.LastWriteTimeUtc,
                    Type = GetFileType(d.Extension)
                });
            }
            foreach (var f in dirInfo.GetFiles())
            {
                ProjectFiles.Add(new ProjectFile
                {
                    Name = f.Name,
                    FullPath = f.FullName,
                    Extension = f.Extension,
                    Size = f.Length,
                    LastModified = f.LastWriteTimeUtc,
                    IsDirectory = false,
                    Type = GetFileType(f.Extension)
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error loading project files: {ex.Message}", LogSource.Project, ex.StackTrace);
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

    private void ChatViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.TokenDisplay) || e.PropertyName == nameof(ChatViewModel.IsProcessing))
            RefreshTabHeader();
    }

    private void ImageGenViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ImageGenViewModel.TokenDisplay) || e.PropertyName == nameof(ImageGenViewModel.IsGenerating))
            RefreshTabHeader();
    }

    private void Config_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.SessionId))
            OnPropertyChanged(nameof(ActiveSessionDisplay));
        if (e.PropertyName == nameof(AppConfig.NvidiaModel))
        {
            OnPropertyChanged(nameof(ActiveEngineDisplay));
            OnPropertyChanged(nameof(HeaderSelectedModel));
        }
        if (e.PropertyName == nameof(AppConfig.ProjectDirectory))
            _shellManager.SetWorkingDirectory(_config.ProjectDirectory);
        // Auto-persist on every change
        _config.Save();
    }

    public void Dispose()
    {
        if (ChatViewModel != null)
            ChatViewModel.PropertyChanged -= ChatViewModel_PropertyChanged;
        if (ImageGenViewModel != null)
            ImageGenViewModel.PropertyChanged -= ImageGenViewModel_PropertyChanged;
        _config.PropertyChanged -= Config_PropertyChanged;
        ImageGenViewModel?.Dispose();
        ChatViewModel?.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
