using GnarShredder.Models.Core;
using GnarShredder.Services.CLI;

namespace GnarShredder.ViewModels.Shared;

public class StatusBarViewModel : ViewModelBase
{
    private readonly AppConfig _config;
    private readonly DualCliManager _dualCliManager;

    private bool _isOnline = true;
    private double _temperature;

    public string ActiveEngineDisplay => $"{_config.SelectedEngine}: {_dualCliManager.ActiveModel}";

    public bool IsOnline
    {
        get => _isOnline;
        set => SetProperty(ref _isOnline, value);
    }

    public double Temperature
    {
        get => _temperature;
        set
        {
            if (value >= 0 && value <= 1.0)
            {
                SetProperty(ref _temperature, value);
                _config.Temperature = value;
            }
        }
    }

    public StatusBarViewModel(AppConfig config, DualCliManager dualCliManager)
    {
        _config = config;
        _dualCliManager = dualCliManager;
        _temperature = config.Temperature;

        // TODO: Start online status check (6-second polling)
    }

    public void UpdateOnlineStatus()
    {
        // TODO: Implement online check
    }

    public void StartOnlineCheck()
    {
        // TODO: Implement 6-second polling
    }
}
