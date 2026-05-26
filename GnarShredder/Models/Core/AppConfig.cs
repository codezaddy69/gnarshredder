using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace GnarShredder.Models.Core;

// AppConfig: portable, per-installation config persisted as JSON to %APPDATA%\GnarShredder
public class AppConfig : INotifyPropertyChanged
{
    private string _projectDirectory = string.Empty;
    private string _sessionId = string.Empty;
    private double _temperature = 0.7;
    private double _cliTimeoutSeconds = 300.0;
    private int _modelListCount = 30;
    private string _providerName = "NVIDIA";
    private string _nvidiaApiKey = string.Empty;
    private string _nvidiaBaseUrl = "https://integrate.api.nvidia.com/v1";
    private string _nvidiaModel = "openai/gpt-oss-120b";
    private string _nvidiaModelSort = "Alphabetical";

    // Tool settings
    private bool _toolsEnabled = false;
    private string _customSystemPrompt = string.Empty;
    private string _readToolScriptPath = string.Empty;
    private bool _allowOutsideProjectRead = false;

    // Chat customization settings
    private string _chatFontFamily = "Segoe UI";
    private int _chatFontSize = 14;
    private string _userBubbleColor = "#0078D4";
    private string _aiBubbleColor = "#CC5500";
    private string _userTextColor = "#FFFFFF";
    private string _aiTextColor = "#FFFFFF";
    private string _chatBackgroundColor = "#1E1E1E";
    private bool _showTimestamps = true;

    public string ProjectDirectory
    {
        get => _projectDirectory;
        set { _projectDirectory = value; OnPropertyChanged(); }
    }

    public string SessionId
    {
        get => _sessionId;
        set { _sessionId = value; OnPropertyChanged(); }
    }

public double Temperature
        {
            get => _temperature;
            set { _temperature = value; OnPropertyChanged(); }
        }
        public int ModelListCount
        {
            get => _modelListCount;
            set { _modelListCount = value; OnPropertyChanged(); }
        }

        public double CliTimeoutSeconds
        {
            get => _cliTimeoutSeconds;
            set { _cliTimeoutSeconds = value; OnPropertyChanged(); }
        }

        // Tool settings
        public bool ToolsEnabled
        {
            get => _toolsEnabled;
            set { if (_toolsEnabled != value) { _toolsEnabled = value; OnPropertyChanged(); } }
        }
        public string CustomSystemPrompt
        {
            get => _customSystemPrompt;
            set { if (_customSystemPrompt != value) { _customSystemPrompt = value; OnPropertyChanged(); } }
        }
        public string ReadToolScriptPath
        {
            get => _readToolScriptPath;
            set { if (_readToolScriptPath != value) { _readToolScriptPath = value; OnPropertyChanged(); } }
        }
        public bool AllowOutsideProjectRead
        {
            get => _allowOutsideProjectRead;
            set { if (_allowOutsideProjectRead != value) { _allowOutsideProjectRead = value; OnPropertyChanged(); } }
        }

        // New NVIDIA provider configuration
        public string ProviderName
        {
            get => _providerName;
            set { _providerName = value; OnPropertyChanged(); }
        }
        public string NvidiaApiKey
        {
            get => _nvidiaApiKey;
            set
            {
                if (_nvidiaApiKey != value)
                {
                    _nvidiaApiKey = value;
                    OnPropertyChanged();
                }
            }
        }
        public string NvidiaBaseUrl
        {
            get => _nvidiaBaseUrl;
            set { _nvidiaBaseUrl = value; OnPropertyChanged(); }
        }
public string NvidiaModel
        {
            get => _nvidiaModel;
            set { _nvidiaModel = value; OnPropertyChanged(); }
        }

        public string NvidiaModelSort
        {
            get => _nvidiaModelSort;
            set { _nvidiaModelSort = value; OnPropertyChanged(); }
        }

        private string _nvidiaImageGenModel = "qwen-image";
        public string NvidiaImageGenModel
        {
            get => _nvidiaImageGenModel;
            set { if (_nvidiaImageGenModel != value) { _nvidiaImageGenModel = value; OnPropertyChanged(); } }
        }

        private string _nvidiaImageGenBaseUrl = "";
        public string NvidiaImageGenBaseUrl
        {
            get => string.IsNullOrWhiteSpace(_nvidiaImageGenBaseUrl) ? NvidiaBaseUrl : _nvidiaImageGenBaseUrl;
            set { if (_nvidiaImageGenBaseUrl != value) { _nvidiaImageGenBaseUrl = value; OnPropertyChanged(); } }
        }

        private int _imageGenWidth = 1344;
        public int ImageGenWidth
        {
            get => _imageGenWidth;
            set { if (_imageGenWidth != value) { _imageGenWidth = value; OnPropertyChanged(); } }
        }

        private int _imageGenHeight = 756;
        public int ImageGenHeight
        {
            get => _imageGenHeight;
            set { if (_imageGenHeight != value) { _imageGenHeight = value; OnPropertyChanged(); } }
        }

        private int _imageGenNumImages = 1;
        public int ImageGenNumImages
        {
            get => _imageGenNumImages;
            set { if (_imageGenNumImages != value) { _imageGenNumImages = value; OnPropertyChanged(); } }
        }

        private string _imageGenAspectRatio = "16:9";
        public string ImageGenAspectRatio
        {
            get => _imageGenAspectRatio;
            set { if (_imageGenAspectRatio != value) { _imageGenAspectRatio = value; OnPropertyChanged(); } }
        }

        private string _imageGenNegativePrompt = "";
        public string ImageGenNegativePrompt
        {
            get => _imageGenNegativePrompt;
            set { if (_imageGenNegativePrompt != value) { _imageGenNegativePrompt = value; OnPropertyChanged(); } }
        }

    // Chat customization properties
    public string ChatFontFamily
    {
        get => _chatFontFamily;
        set { _chatFontFamily = value; OnPropertyChanged(); }
    }
    public int ChatFontSize
    {
        get => _chatFontSize;
        set { _chatFontSize = value; OnPropertyChanged(); }
    }
    public string UserBubbleColor
    {
        get => _userBubbleColor;
        set { _userBubbleColor = value; OnPropertyChanged(); }
    }
    public string AiBubbleColor
    {
        get => _aiBubbleColor;
        set { _aiBubbleColor = value; OnPropertyChanged(); }
    }
    public string UserTextColor
    {
        get => _userTextColor;
        set { _userTextColor = value; OnPropertyChanged(); }
    }
    public string AiTextColor
    {
        get => _aiTextColor;
        set { _aiTextColor = value; OnPropertyChanged(); }
    }
    public string ChatBackgroundColor
    {
        get => _chatBackgroundColor;
        set { _chatBackgroundColor = value; OnPropertyChanged(); }
    }
    public bool ShowTimestamps
    {
        get => _showTimestamps;
        set { _showTimestamps = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private const string ConfigFileName = "gnarshredder-config.json";

    // Store config in user-writable location
    public static string GetConfigPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var configDir = Path.Combine(appData, "GnarShredder");
        Directory.CreateDirectory(configDir);
        return Path.Combine(configDir, ConfigFileName);
    }

    // Sync save
    public void Save()
    {
        try
        {
            var configPath = GetConfigPath();
            var directory = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
        }
        catch
        {
            // Don't throw — auto-save should never crash the app
        }
    }

    // Sync load
    public static AppConfig Load()
    {
        try
        {
            var configPath = GetConfigPath();
            if (!File.Exists(configPath))
            {
                return new AppConfig();
            }

            var json = File.ReadAllText(configPath);
            var cfg = JsonSerializer.Deserialize<AppConfig>(json);
            return cfg ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }
}
