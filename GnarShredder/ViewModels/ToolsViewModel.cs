using System;
using System.Windows.Forms;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.Models.Console;
using GnarShredder.Services.Logging;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels;

public class ToolsViewModel : ViewModelBase
{
    private readonly AppConfig _config;

    public ToolsViewModel(AppConfig config, ConsoleLogger consoleLogger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _ = consoleLogger ?? throw new ArgumentNullException(nameof(consoleLogger));
        BrowseScriptPathCommand = new RelayCommand(BrowseScriptPath);
    }

    public AppConfig Config => _config;

    public ICommand BrowseScriptPathCommand { get; }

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
