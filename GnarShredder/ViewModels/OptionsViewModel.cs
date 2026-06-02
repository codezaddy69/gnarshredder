using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Linq;
using System.Windows.Input;
using System.Collections.Generic;
using System.Threading;

using GnarShredder.Models.Core;
using GnarShredder.ViewModels.ImageGen;
using GnarShredder.ViewModels.Options;
using GnarShredder.ViewModels.Shared;
using OpenAI;
using OpenAI.Models;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Tools;
using GnarShredder.Services.Metadata;
using GnarShredder.Models.Console;

namespace GnarShredder.ViewModels
{
public enum ModelSortOption
{
    Alphabetical,
    NewestFirst,
    Owner
}
    public class OptionsViewModel : ViewModelBase
    {
        private readonly AppConfig _config;
        private readonly ConsoleLogger _consoleLogger;
        private int _refreshBusy;

        public ImageGenViewModel? ImageGenViewModel { get; set; }
        public ModelsTabViewModel? ModelsTabViewModel { get; set; }

        public OptionsViewModel(AppConfig config, ConsoleLogger consoleLogger, DynamicSystemPromptBuilder promptBuilder)
        {
            try
            {
                _config = config ?? throw new ArgumentNullException(nameof(config));
                _consoleLogger = consoleLogger ?? throw new ArgumentNullException(nameof(consoleLogger));
                _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
                ModelsTabViewModel = new ModelsTabViewModel(new ModelMetadataProvider(), config);
                _consoleLogger.LogInfo("OptionsViewModel initialized", LogSource.System);
                _config.PropertyChanged += Config_PropertyChanged;
                _consoleLogger.LogInfo("OptionsViewModel: config change handler registered", LogSource.System);
            }
            catch (Exception ex)
            {
                consoleLogger?.LogError($"OptionsViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
                throw;
            }
        }

        private async void Config_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            _consoleLogger?.LogInfo($"Config changed: {e.PropertyName}", LogSource.System);
            if (e.PropertyName == nameof(Config.ProviderName) || e.PropertyName == nameof(Config.NvidiaModelSort) || e.PropertyName == nameof(Config.ShowFreeModelsOnly))
            {
                if (!System.Windows.Application.Current.Dispatcher.CheckAccess())
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(RefreshModelsAsync);
                else
                    await RefreshModelsAsync();
            }
        }

        public AppConfig Config => _config;

        // ==== Model sort handling ==== 
        public IEnumerable<ModelSortOption> ModelSortOptions => Enum.GetValues(typeof(ModelSortOption)).Cast<ModelSortOption>();
        public ModelSortOption SelectedModelSort
        {
            get => Enum.TryParse<ModelSortOption>(_config.NvidiaModelSort, out var opt) ? opt : ModelSortOption.Alphabetical;
            set
            {
                _config.NvidiaModelSort = value.ToString();
                OnPropertyChanged(nameof(SelectedModelSort));
            }
        }

        // ==== Model list handling ====
        public ObservableCollection<string> AvailableModels { get; } = new ObservableCollection<string>();

        public void InitializeSelection()
        {
            OnPropertyChanged(nameof(Config));
            _consoleLogger.LogInfo($"Initialized model selection: {_config.NvidiaModel}", LogSource.System);
        }

        public async System.Threading.Tasks.Task RefreshModelsAsync()
        {
            if (Interlocked.CompareExchange(ref _refreshBusy, 1, 0) != 0)
            {
                _consoleLogger?.LogInfo("Model refresh already in progress, skipping", LogSource.System);
                return;
            }
            try
            {
                _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => AvailableModels.Clear());
            }
            catch
            {
                Interlocked.Exchange(ref _refreshBusy, 0);
                return;
            }

            if (string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
            {
                _consoleLogger.LogWarning("Cannot load models - NVIDIA API key missing", LogSource.System);
                return;
            }
            try
            {
                _consoleLogger.LogInfo("Requesting model list from NVIDIA provider", LogSource.System);
                var clientOptions = new OpenAI.OpenAIClientOptions { Endpoint = new Uri(_config.NvidiaBaseUrl) };
                var client = new OpenAI.OpenAIClient(new System.ClientModel.ApiKeyCredential(_config.NvidiaApiKey), clientOptions);
                var response = await client.GetOpenAIModelClient().GetModelsAsync();
                var max = _config.ModelListCount > 0 ? _config.ModelListCount : 30;
                var sort = _config.NvidiaModelSort;
                IEnumerable<OpenAI.Models.OpenAIModel> sorted = response.Value;
                if (_config.ShowFreeModelsOnly)
                {
                    sorted = sorted.Where(m => AppConfig.KnownFreeModelIds.Contains(m.Id));
                    _consoleLogger?.LogInfo($"Filtered to free models: {sorted.Count()} available", LogSource.System);
                }
                switch (sort)
                {
                    case "NewestFirst":
                        sorted = sorted.OrderByDescending(m => m.CreatedAt);
                        break;
                    case "Owner":
                        sorted = sorted.OrderBy(m => m.OwnedBy).ThenBy(m => m.Id);
                        break;
                    case "Alphabetical":
                    default:
                        sorted = sorted.OrderBy(m => m.Id);
                        break;
                }
                foreach (var model in sorted.Take(max))
                {
                    _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => AvailableModels.Add(model.Id));
                }
                _consoleLogger?.LogInfo($"Loaded {AvailableModels.Count} model(s) from NVIDIA", LogSource.System);
                if (AvailableModels.Count == 0)
                {
                    _consoleLogger?.LogWarning("API returned 0 models — falling back to KnownFreeModelIds", LogSource.System);
                    foreach (var id in AppConfig.KnownFreeModelIds.Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30))
                    {
                        _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => AvailableModels.Add(id));
                    }
                }
            }
            catch (Exception ex)
            {
                _consoleLogger?.LogError($"Failed to load models: {ex.Message}", LogSource.System);
            }
            finally
            {
                Interlocked.Exchange(ref _refreshBusy, 0);
            }
        }

        private readonly DynamicSystemPromptBuilder _promptBuilder;
        public string EffectiveSystemPrompt => _promptBuilder.Build(_config.CustomSystemPrompt, _config);

        // ==== Color‑picker commands ==== 
        public Shared.RelayCommand PickUserBubbleColorCommand => new Shared.RelayCommand(PickUserBubbleColor);
        public Shared.RelayCommand PickAiBubbleColorCommand => new Shared.RelayCommand(PickAiBubbleColor);
        public Shared.RelayCommand PickUserTextColorCommand => new Shared.RelayCommand(PickUserTextColor);
        public Shared.RelayCommand PickAiTextColorCommand => new Shared.RelayCommand(PickAiTextColor);

        private void PickUserBubbleColor()
        {
            PickColor(_config.UserBubbleColor, color => _config.UserBubbleColor = color);
        }

        private void PickAiBubbleColor()
        {
            PickColor(_config.AiBubbleColor, color => _config.AiBubbleColor = color);
        }

        private void PickUserTextColor()
        {
            PickColor(_config.UserTextColor, color => _config.UserTextColor = color);
        }

        private void PickAiTextColor()
        {
            PickColor(_config.AiTextColor, color => _config.AiTextColor = color);
        }

        private void PickColor(string currentHex, Action<string> setColor)
        {
            var colorDialog = new ColorDialog();
            if (!string.IsNullOrEmpty(currentHex) && currentHex.StartsWith("#"))
            {
                try
                {
                    var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(currentHex);
                    colorDialog.Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B);
                }
                catch { }
            }

            if (colorDialog.ShowDialog() == DialogResult.OK)
            {
                var selectedColor = colorDialog.Color;
                var hex = $"#{selectedColor.R:X2}{selectedColor.G:X2}{selectedColor.B:X2}";
                setColor(hex);
            }
        }
    }
}
