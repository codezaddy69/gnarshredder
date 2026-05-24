using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels.ImageGen;

public class ImageGenViewModel : ViewModelBase
{
    private readonly AppConfig _config;
    private readonly ConsoleLogger _logger;
    private readonly HttpClient _httpClient;

    private string _inputText = string.Empty;
    private bool _isGenerating;
    private double _zoomLevel = 1.0;
    private GeneratedImage? _selectedImage;

    public ObservableCollection<ChatMessage> Messages { get; } = new();
    public ObservableCollection<GeneratedImage> Images { get; } = new();

    public string InputText
    {
        get => _inputText;
        set => SetProperty(ref _inputText, value);
    }

    public bool IsGenerating
    {
        get => _isGenerating;
        set => SetProperty(ref _isGenerating, value);
    }

    public double ZoomLevel
    {
        get => _zoomLevel;
        set
        {
            var clamped = Math.Clamp(value, 0.1, 10.0);
            if (SetProperty(ref _zoomLevel, clamped))
                OnPropertyChanged(nameof(ZoomPercent));
        }
    }

    public int ZoomPercent => (int)(_zoomLevel * 100);

    public GeneratedImage? SelectedImage
    {
        get => _selectedImage;
        set => SetProperty(ref _selectedImage, value);
    }

    public AppConfig Config => _config;

    public ICommand GenerateCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand ZoomResetCommand { get; }

    public ImageGenViewModel(AppConfig config, ConsoleLogger logger)
    {
        try
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClient = new HttpClient();

            GenerateCommand = new RelayCommand(Generate, () => !string.IsNullOrWhiteSpace(InputText) && !IsGenerating);
            ZoomInCommand = new RelayCommand(() => ZoomLevel += 0.25);
            ZoomOutCommand = new RelayCommand(() => ZoomLevel -= 0.25);
            ZoomResetCommand = new RelayCommand(() => ZoomLevel = 1.0);

            _logger.LogInfo("ImageGenViewModel initialized", LogSource.System);
        }
        catch (Exception ex)
        {
            logger?.LogError($"ImageGenViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
            throw;
        }
    }

    private async void Generate()
    {
        var prompt = InputText.Trim();
        if (string.IsNullOrWhiteSpace(prompt)) return;

        Messages.Add(new ChatMessage { Role = "User", Content = prompt });
        InputText = string.Empty;
        IsGenerating = true;

        try
        {
            _logger.LogInfo($"[ImageGen] Generating image for: {prompt}", LogSource.Chat);

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_config.NvidiaBaseUrl}/images/generations");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.NvidiaApiKey);

            var body = new
            {
                model = _config.NvidiaModel,
                prompt,
                n = 1,
                response_format = "b64_json"
            };
            request.Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var data = doc.RootElement.GetProperty("data")[0];

            BitmapSource? bitmap = null;
            string? imageUrl = null;

            if (data.TryGetProperty("b64_json", out var b64))
            {
                var bytes = Convert.FromBase64String(b64.GetString()!);
                using var ms = new MemoryStream(bytes);
                bitmap = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            else if (data.TryGetProperty("url", out var url))
            {
                imageUrl = url.GetString();
                using var imgResponse = await _httpClient.GetAsync(imageUrl);
                imgResponse.EnsureSuccessStatusCode();
                using var imgStream = await imgResponse.Content.ReadAsStreamAsync();
                using var ms = new MemoryStream();
                await imgStream.CopyToAsync(ms);
                ms.Position = 0;
                bitmap = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }

            var generated = new GeneratedImage
            {
                Prompt = prompt,
                ImageSource = bitmap,
                ImageUrl = imageUrl
            };

            Images.Insert(0, generated);
            SelectedImage = generated;

            Messages.Add(new ChatMessage
            {
                Role = "Assistant",
                Content = $"Generated image: {prompt}",
                Timestamp = DateTime.UtcNow
            });

            _logger.LogInfo($"[ImageGen] Image generated successfully ({bitmap?.PixelWidth}x{bitmap?.PixelHeight})", LogSource.Chat);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError($"[ImageGen] API request failed: {ex.Message}", LogSource.Chat);
            Messages.Add(new ChatMessage { Role = "System", Content = $"Error: {ex.Message}", IsError = true });
        }
        catch (JsonException ex)
        {
            _logger.LogError($"[ImageGen] Failed to parse response: {ex.Message}", LogSource.Chat);
            Messages.Add(new ChatMessage { Role = "System", Content = $"Error parsing response: {ex.Message}", IsError = true });
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ImageGen] Unexpected error: {ex.Message}", LogSource.Chat, ex.StackTrace);
            Messages.Add(new ChatMessage { Role = "System", Content = $"Unexpected error: {ex.Message}", IsError = true });
        }
        finally
        {
            IsGenerating = false;
        }
    }
}
