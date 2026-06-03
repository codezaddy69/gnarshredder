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
    // Maximum recursion depth for tool call chains (defensive safeguard)
    private int _maxToolRecursionDepth = 10;

    // Tool settings
    private bool _toolsEnabled = true;
    private string _customSystemPrompt = string.Empty;
    private string _readToolScriptPath = string.Empty;
    private bool _allowOutsideProjectRead = false;
    private int _searchMaxResults = 100;
    private long _searchMaxFileSize = 10 * 1024 * 1024; // 10 MB
    private string _selectedEngine = "NVIDIA";
    private bool _showFreeModelsOnly = false;
        private bool _forceUseFreeModels = false;
    private bool _enableGrepSearch = true;
    private bool _enableGlobSearch = true;
    private bool _enableFindFile = true;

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
        public int SearchMaxResults
        {
            get => _searchMaxResults;
            set { if (_searchMaxResults != value) { _searchMaxResults = Math.Clamp(value, 1, 10000); OnPropertyChanged(); } }
        }
        public long SearchMaxFileSize
        {
            get => _searchMaxFileSize;
            set { if (_searchMaxFileSize != value) { _searchMaxFileSize = Math.Clamp(value, 1024, 1024L * 1024 * 1024); OnPropertyChanged(); } }
        }

        public bool ShowFreeModelsOnly
        {
            get => _showFreeModelsOnly;
            set { if (_showFreeModelsOnly != value) { _showFreeModelsOnly = value; OnPropertyChanged(); } }
        }

        /// <summary>
        /// When true, skips any remote model fetch and uses only the known free‑model list.
        /// Useful for offline scenarios or when the NVIDIA endpoint is unreachable.
        /// </summary>
        public bool ForceUseFreeModels
        {
            get => _forceUseFreeModels;
            set { if (_forceUseFreeModels != value) { _forceUseFreeModels = value; OnPropertyChanged(); } }
        }

        public bool EnableGrepSearch
        {
            get => _enableGrepSearch;
            set { if (_enableGrepSearch != value) { _enableGrepSearch = value; OnPropertyChanged(); } }
        }
        public bool EnableGlobSearch
        {
            get => _enableGlobSearch;
            set { if (_enableGlobSearch != value) { _enableGlobSearch = value; OnPropertyChanged(); } }
        }
        public bool EnableFindFile
        {
            get => _enableFindFile;
            set { if (_enableFindFile != value) { _enableFindFile = value; OnPropertyChanged(); } }
        }

        public string SelectedEngine
        {
            get => _selectedEngine;
            set { if (_selectedEngine != value) { _selectedEngine = value; OnPropertyChanged(); } }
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

        /// <summary>
        /// Maximum recursion depth for tool call chains. Defensive limit to avoid infinite loops.
        /// </summary>
        public int MaxToolRecursionDepth
        {
            get => _maxToolRecursionDepth;
            set
            {
                // Enforce a sane minimum and maximum (1..100)
                if (value < 1) value = 1;
                if (value > 100) value = 100;
                if (_maxToolRecursionDepth != value)
                {
                    _maxToolRecursionDepth = value;
                    OnPropertyChanged();
                }
            }
        }

        private string _imageGenProvider = "Gemini";
        public string ImageGenProvider
        {
            get => _imageGenProvider;
            set { if (_imageGenProvider != value) { _imageGenProvider = value; OnPropertyChanged(); } }
        }

        private string _geminiApiKey = "";
        public string GeminiApiKey
        {
            get => _geminiApiKey;
            set { if (_geminiApiKey != value) { _geminiApiKey = value; OnPropertyChanged(); } }
        }

        private string _geminiImageGenModel = "gemini-2.5-flash";
        public string GeminiImageGenModel
        {
            get => _geminiImageGenModel;
            set { if (_geminiImageGenModel != value) { _geminiImageGenModel = value; OnPropertyChanged(); } }
        }

        private string _nvidiaImageGenModel = "qwen/qwen-image";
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

        private bool _imageGenAutoSave = false;
        public bool ImageGenAutoSave
        {
            get => _imageGenAutoSave;
            set { if (_imageGenAutoSave != value) { _imageGenAutoSave = value; OnPropertyChanged(); } }
        }

        private string _imageGenOutputPath = "";
        public string ImageGenOutputPath
        {
            get => _imageGenOutputPath;
            set { if (_imageGenOutputPath != value) { _imageGenOutputPath = value; OnPropertyChanged(); } }
        }

        private int _imageGenTimeoutSeconds = 120;
        public int ImageGenTimeoutSeconds
        {
            get => _imageGenTimeoutSeconds;
            set { if (_imageGenTimeoutSeconds != value) { _imageGenTimeoutSeconds = value; OnPropertyChanged(); } }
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
        // Store configuration alongside the project (same folder as the executable or the working directory)
        // This makes the config portable and visible to the user without hidden AppData paths.
        var configDir = Directory.GetCurrentDirectory();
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

    /// <summary>Verified free endpoint model IDs for NVIDIA API.</summary>
    public static readonly System.Collections.Generic.HashSet<string> KnownFreeModelIds = new(System.StringComparer.Ordinal)
    {
        "abacusai/dracarys-llama-3.1-70b-instruct",
        "bytedance/seed-oss-36b-instruct",
        "deepseek-ai/deepseek-v4-flash",
        "deepseek-ai/deepseek-v4-pro",
        "google/gemma-2-2b-it",
        "google/gemma-3n-e2b-it",
        "google/gemma-3n-e4b-it",
        "google/gemma-4-31b-it",
        "meta/llama-3.1-70b-instruct",
        "meta/llama-3.1-8b-instruct",
        "meta/llama-3.2-11b-vision-instruct",
        "meta/llama-3.2-1b-instruct",
        "meta/llama-3.2-3b-instruct",
        "meta/llama-3.2-90b-vision-instruct",
        "meta/llama-3.3-70b-instruct",
        "meta/llama-4-maverick-17b-128e-instruct",
        "meta/llama-guard-4-12b",
        "microsoft/phi-4-mini-instruct",
        "microsoft/phi-4-multimodal-instruct",
        "minimaxai/minimax-m2.7",
        "mistralai/ministral-14b-instruct-2512",
        "mistralai/mistral-7b-instruct-v0.3",
        "mistralai/mistral-large-3-675b-instruct-2512",
        "mistralai/mistral-medium-3.5-128b",
        "mistralai/mistral-nemotron",
        "mistralai/mistral-small-4-119b-2603",
        "mistralai/mixtral-8x7b-instruct-v0.1",
        "moonshotai/kimi-k2.6",
        "nvidia/gliner-pii",
        "nvidia/ising-calibration-1-35b-a3b",
        "nvidia/llama-3.1-nemoguard-8b-content-safety",
        "nvidia/llama-3.1-nemoguard-8b-topic-control",
        "nvidia/llama-3.1-nemotron-nano-8b-v1",
        "nvidia/llama-3.1-nemotron-nano-vl-8b-v1",
        "nvidia/llama-3.1-nemotron-safety-guard-8b-v3",
        "nvidia/llama-3.3-nemotron-super-49b-v1",
        "nvidia/llama-3.3-nemotron-super-49b-v1.5",
        "nvidia/nemotron-3-content-safety",
        "nvidia/nemotron-3-nano-30b-a3b",
        "nvidia/nemotron-3-nano-omni-30b-a3b-reasoning",
        "nvidia/nemotron-3-super-120b-a12b",
        "nvidia/nemotron-content-safety-reasoning-4b",
        "nvidia/nemotron-mini-4b-instruct",
        "nvidia/nemotron-nano-12b-v2-vl",
        "nvidia/nvidia-nemotron-nano-9b-v2",
        "nvidia/riva-translate-4b-instruct-v1.1",
        "openai/gpt-oss-120b",
        "openai/gpt-oss-20b",
        "qwen/qwen3.5-122b-a10b",
        "qwen/qwen3.5-397b-a17b",
        "qwen/qwen3-coder-480b-a35b-instruct",
        "qwen/qwen3-next-80b-a3b-instruct",
        "sarvamai/sarvam-m",
        "stepfun-ai/step-3.5-flash",
        "stockmark/stockmark-2-100b-instruct",
        "upstage/solar-10.7b-instruct",
        "z-ai/glm-5.1"
    };
}
