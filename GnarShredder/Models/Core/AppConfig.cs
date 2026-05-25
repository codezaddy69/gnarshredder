using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace GnarShredder.Models.Core;

// AppConfig: portable, per-installation config with dual-CLI support and async I/O
public class AppConfig : INotifyPropertyChanged
{
    private string _geminiCliPath = "gemini";
    private string _opencodeCliPath = string.Empty;
    private string _projectDirectory = string.Empty;
    private string _selectedEngine = "Gemini";
    private string _selectedModelGemini = "gemini-2.5-flash";
    private string _selectedModelOpencode = "opencode/big-pickle";
    private string _sessionId = string.Empty;
    private string _currentGeminiSessionId = string.Empty;
    private string _outputFormat = "stream-json";
    private bool _autoApproveTools = false;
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

    // Per-tool paths
    public string GeminiCliPath
    {
        get => _geminiCliPath;
        set { _geminiCliPath = value; OnPropertyChanged(); }
    }
    public string OpencodeCliPath
    {
        get => _opencodeCliPath;
        set { _opencodeCliPath = value; OnPropertyChanged(); }
    }
    public string ProjectDirectory
    {
        get => _projectDirectory;
        set { _projectDirectory = value; OnPropertyChanged(); }
    }

    // Active engine
    public string SelectedEngine
    {
        get => _selectedEngine;
        set { _selectedEngine = value; OnPropertyChanged(); }
    }

    // Per-tool settings
    public string SelectedModelGemini
    {
        get => _selectedModelGemini;
        set { _selectedModelGemini = value; OnPropertyChanged(); }
    }
    public string SelectedModelOpencode
    {
        get => _selectedModelOpencode;
        set { _selectedModelOpencode = value; OnPropertyChanged(); }
    }
    public string SessionId
    {
        get => _sessionId;
        set { _sessionId = value; OnPropertyChanged(); }
    }

    public string CurrentGeminiSessionId
    {
        get => _currentGeminiSessionId;
        set { _currentGeminiSessionId = value; OnPropertyChanged(); }
    }
    public string OutputFormat
    {
        get => _outputFormat;
        set { _outputFormat = value; OnPropertyChanged(); }
    }
    public bool AutoApproveTools
    {
        get => _autoApproveTools;
        set { _autoApproveTools = value; OnPropertyChanged(); }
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
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GnarShredder", "gnarshredder.log");

    // Simple logger
    public static void Log(string message)
    {
        try
        {
            var line = $"[{DateTime.UtcNow:O}] {message}{Environment.NewLine}";
            File.AppendAllText(LogPath, line);
        }
        catch
        {
            // Swallow logging errors to avoid impacting app startup
        }
    }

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
            Log($"Saving config to {configPath}");
            var directory = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
            Log($"Config saved successfully");
        }
        catch (Exception ex)
        {
            Log($"Error saving config: {ex.GetType().Name}: {ex.Message}");
            // Don't throw — auto-save should never crash the app
        }
    }

    // Sync load
    public static AppConfig Load()
    {
        try
        {
            var configPath = GetConfigPath();
            Log($"Config path: {configPath}");
            if (!File.Exists(configPath))
            {
                Log("No config found; using defaults.");
                return new AppConfig();
            }

            var json = File.ReadAllText(configPath);
            Log($"Read {json.Length} bytes from config file");
            var cfg = JsonSerializer.Deserialize<AppConfig>(json);
            Log($"Config loaded successfully");
            return cfg ?? new AppConfig();
        }
        catch (Exception ex)
        {
            Log($"Error loading config: {ex.GetType().Name}: {ex.Message} — using defaults");
            return new AppConfig();
        }
    }



    // Gemini CLI detection: check known paths, then PATH
    public static string FindGeminiExecutable()
    {
        // Explicit user/system locations (portable / user-specific)
        var explicitPaths = new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "gemini.cmd"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "gemini.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "gemini.cmd"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "npm", "gemini.exe")
        };
        foreach (var p in explicitPaths)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(p) && File.Exists(p))
                {
                    Log("Gemini found explicit path: " + p);
                    return p;
                }
            }
            catch { }
        }

        // PATH search
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var f1 = Path.Combine(dir, "gemini.cmd"); if (File.Exists(f1)) { Log("Gemini found in PATH: "+f1); return f1; }
                var f2 = Path.Combine(dir, "gemini.exe"); if (File.Exists(f2)) { Log("Gemini found in PATH: "+f2); return f2; }
                var f3 = Path.Combine(dir, "gemini"); if (File.Exists(f3)) { Log("Gemini found in PATH: "+f3); return f3; }
            }
            catch { }
        }

        Log("Gemini not found on disk; fallback to npx");
        return "npx @google/gemini-cli";
    }

    // OpenCode detection
    public static string FindOpencodeExecutable()
    {
        var explicitDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpencodeUI", "OpenCode");
        foreach (var exe in new[] { "opencode.exe", "OpenCode.exe", "opencode.cmd" })
        {
            var p = Path.Combine(explicitDir, exe);
            if (File.Exists(p)) { Log("OpenCode detected at: " + p); return p; }
        }
        var explicitDir86 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "OpencodeUI", "OpenCode");
        foreach (var exe in new[] { "opencode.exe", "OpenCode.exe", "opencode.cmd" })
        {
            var p = Path.Combine(explicitDir86, exe);
            if (File.Exists(p)) { Log("OpenCode detected at: " + p); return p; }
        }
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var exe in new[] { "opencode.exe","OpenCode.exe","opencode.cmd" })
            {
                var p = Path.Combine(dir, exe);
                if (File.Exists(p)) { Log("OpenCode found in PATH: "+p); return p; }
            }
        }
        Log("OpenCode not found on disk; fallback to npx");
        return "npx @opencode/cli";
    }

    /// <summary>
    /// Helper that maps the current AppConfig into a strongly‑typed NvidiaSettings instance.
    /// Used by the Generic Host to configure the OpenAI client.
    /// </summary>
    public NvidiaSettings GetNvidiaSettings()
    {
        return new NvidiaSettings
        {
            ApiKey = this.NvidiaApiKey,
            BaseUrl = this.NvidiaBaseUrl,
            Model = this.NvidiaModel
        };
    }
}
