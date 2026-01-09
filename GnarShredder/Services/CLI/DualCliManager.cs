using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using GnarShredder.Models.Core;

namespace GnarShredder.Services.CLI
{
    public class DualCliManager : INotifyPropertyChanged
    {
    private AppConfig _config;

    public bool IsGeminiActive => _config.SelectedEngine == "Gemini";
    public bool IsOpencodeActive => _config.SelectedEngine == "OpenCode";

    public string ActiveCliPath => IsGeminiActive ? _config.GeminiCliPath : _config.OpencodeCliPath;

    public DualCliManager(AppConfig config)
    {
        _config = config;
        _config.PropertyChanged += (s, e) => OnPropertyChanged(nameof(ActiveCliPath));
        _config.PropertyChanged += (s, e) => OnPropertyChanged(nameof(ActiveModel));
    }

    public string ActiveModel => IsGeminiActive ? _config.SelectedModelGemini : _config.SelectedModelOpencode;

        public void SwitchToGemini()
        {
            if (string.IsNullOrWhiteSpace(_config.GeminiCliPath) || _config.GeminiCliPath == "gemini")
            {
                _config.GeminiCliPath = AppConfig.FindGeminiExecutable();
                _config.Save();
            }
            _config.SelectedEngine = "Gemini";
        }

        public void SwitchToOpencode()
        {
            if (string.IsNullOrWhiteSpace(_config.OpencodeCliPath))
            {
                _config.OpencodeCliPath = AppConfig.FindOpencodeExecutable();
                _config.Save();
            }
            _config.SelectedEngine = "OpenCode";
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}