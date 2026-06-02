using System.Collections.ObjectModel;
using System.Windows.Forms;
using System.Windows.Input;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Tools;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels;

    public class ToolsViewModel : ViewModelBase
    {
        private readonly AppConfig _config;
        private readonly ConsoleLogger _logger;
        private readonly ToolRegistry _registry;
        private readonly DynamicSystemPromptBuilder _promptBuilder;


    private string _selectedToolTab = "File Tools";

        public ToolsViewModel(AppConfig config, ConsoleLogger logger, ToolRegistry registry, DynamicSystemPromptBuilder promptBuilder)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));


        BrowseScriptPathCommand = new RelayCommand(BrowseScriptPath);
        SelectToolTabCommand = new RelayCommand<string>(SelectToolTab);

        LoadTools();
        _logger.LogInfo($"ToolsViewModel: {_registry.GetAllTools().Count} tools loaded.", LogSource.Tools);
    }

        public AppConfig Config => _config;

        // System prompt (editable) lives in Config.CustomSystemPrompt.
        // The effective prompt (read‑only) includes the tool list and any custom suffix.
        public string EffectiveSystemPrompt => _promptBuilder.Build(_config.CustomSystemPrompt, _config);

    public string SelectedToolTab
    {
        get => _selectedToolTab;
        set => SetProperty(ref _selectedToolTab, value);
    }

    public ObservableCollection<string> ToolTabs { get; } = new()
    {
        "File Tools",
        "Search Tools"
    };

    public ObservableCollection<ITool> FileTools { get; } = new();
    public ObservableCollection<ITool> SearchTools { get; } = new();

    public ICommand BrowseScriptPathCommand { get; }
    public ICommand SelectToolTabCommand { get; }

    private void SelectToolTab(string tab)
    {
        SelectedToolTab = tab ?? "File Tools";
        _logger.LogInfo($"ToolsViewModel: tab switched to '{tab}'", LogSource.Tools);
    }

    private void LoadTools()
    {
        FileTools.Clear();
        SearchTools.Clear();

        foreach (var tool in _registry.GetAllTools())
        {
            switch (tool.Name)
            {
                case "read_file":
                case "list_directory":
                    FileTools.Add(tool);
                    break;
                case "grep_search":
                case "glob_search":
                case "find_file":
                    SearchTools.Add(tool);
                    break;
            }
        }
    }

    private void BrowseScriptPath()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Read Tool Script",
            Filter = "Executables and Scripts (*.exe;*.bat;*.cmd;*.ps1;*.py)|*.exe;*.bat;*.cmd;*.ps1;*.py|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            Config.ReadToolScriptPath = dialog.FileName;
        }
    }
}
