using GnarShredder.Models.Core;

namespace GnarShredder.ViewModels.Shared;

public class StatusBarViewModel : ViewModelBase
{
    private readonly AppConfig _config;

    public StatusBarViewModel(AppConfig config)
    {
        _config = config;
    }

    public string ActiveEngineDisplay => $"NVIDIA: {_config.NvidiaModel}";

    public string ActiveSessionDisplay =>
        !string.IsNullOrWhiteSpace(_config.SessionId) ? $"Session: {_config.SessionId}" : "Session: None";

    public double Temperature
    {
        get => _config.Temperature;
        set
        {
            if (value >= 0 && value <= 1)
            {
                _config.Temperature = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsOnline { get; set; } = true; // placeholder for future online status checks
}
