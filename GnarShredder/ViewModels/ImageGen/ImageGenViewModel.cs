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
    private string _negativePrompt = string.Empty;
    private bool _isGenerating;
    private double _zoomLevel = 1.0;
    private GeneratedImage? _selectedImage;
    private string _statusText = string.Empty;
    private string _aspectRatio = "1:1";
    private int _imageWidth = 1024;
    private int _imageHeight = 1024;
    private int _numImages = 1;
    private int _estimatedTokens;
    private double _estimatedCost;

    public ObservableCollection<ChatMessage> Messages { get; } = new();
    public ObservableCollection<GeneratedImage> Images { get; } = new();

    public string InputText
    {
        get => _inputText;
        set => SetProperty(ref _inputText, value);
    }

    public string NegativePrompt
    {
        get => _negativePrompt;
        set => SetProperty(ref _negativePrompt, value);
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

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string AspectRatio
    {
        get => _aspectRatio;
        set
        {
            if (SetProperty(ref _aspectRatio, value))
                ApplyAspectRatio(value);
        }
    }

    public int ImageWidth
    {
        get => _imageWidth;
        set
        {
            if (SetProperty(ref _imageWidth, Math.Clamp(value, 256, 2048)))
                UpdateEstimatedTokens();
        }
    }

    public int ImageHeight
    {
        get => _imageHeight;
        set
        {
            if (SetProperty(ref _imageHeight, Math.Clamp(value, 256, 2048)))
                UpdateEstimatedTokens();
        }
    }

    public int NumImages
    {
        get => _numImages;
        set
        {
            if (SetProperty(ref _numImages, Math.Clamp(value, 1, 4)))
                UpdateEstimatedTokens();
        }
    }

    public int EstimatedTokens
    {
        get => _estimatedTokens;
        set => SetProperty(ref _estimatedTokens, value);
    }

    public double EstimatedCost
    {
        get => _estimatedCost;
        set => SetProperty(ref _estimatedCost, value);
    }

    public string SelectedImageGenModel
    {
        get => _config.NvidiaImageGenModel;
        set
        {
            if (_config.NvidiaImageGenModel != value)
            {
                _config.NvidiaImageGenModel = value;
                OnPropertyChanged();
            }
        }
    }

    public string TokenDisplay => $"Tokens: ~{_estimatedTokens} | Cost: ${_estimatedCost:F4} (est)";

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

            ApplyAspectRatio("1:1");

            _logger.LogInfo("ImageGenViewModel initialized", LogSource.System);
        }
        catch (Exception ex)
        {
            logger?.LogError($"ImageGenViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
            throw;
        }
    }

    private void ApplyAspectRatio(string ratio)
    {
        switch (ratio)
        {
            case "1:1": ImageWidth = 1024; ImageHeight = 1024; break;
            case "16:9": ImageWidth = 1344; ImageHeight = 756; break;
            case "9:16": ImageWidth = 756; ImageHeight = 1344; break;
            case "4:3": ImageWidth = 1216; ImageHeight = 912; break;
            case "3:4": ImageWidth = 912; ImageHeight = 1216; break;
            case "3:2": ImageWidth = 1152; ImageHeight = 768; break;
            case "2:3": ImageWidth = 768; ImageHeight = 1152; break;
        }
        UpdateEstimatedTokens();
    }

    private void UpdateEstimatedTokens()
    {
        var wordCount = (InputText?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length ?? 0)
                      + (NegativePrompt?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length ?? 0);
        var imagePixels = (double)_imageWidth * _imageHeight;
        var pixelTokens = imagePixels / 750.0;
        EstimatedTokens = (int)(wordCount * 1.3 + pixelTokens * _numImages);
        EstimatedCost = EstimatedTokens * 0.0001;
        OnPropertyChanged(nameof(TokenDisplay));
    }

    private async void Generate()
    {
        var prompt = InputText.Trim();
        if (string.IsNullOrWhiteSpace(prompt)) return;

        StatusText = "";
        IsGenerating = true;
        OnPropertyChanged(nameof(TokenDisplay));

        try
        {
            _logger.LogInfo($"[ImageGen] Generating image for: {prompt}", LogSource.Chat);

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_config.NvidiaImageGenBaseUrl}/images/generations");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.NvidiaApiKey);

            var body = new
            {
                model = _config.NvidiaImageGenModel,
                prompt,
                n = _numImages,
                response_format = "b64_json",
                negative_prompt = string.IsNullOrWhiteSpace(NegativePrompt) ? null : NegativePrompt,
                width = _imageWidth,
                height = _imageHeight
            };
            request.Content = new StringContent(JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var data = doc.RootElement.GetProperty("data");

            int generatedCount = 0;
            for (int i = 0; i < data.GetArrayLength(); i++)
            {
                var item = data[i];

                BitmapSource? bitmap = null;
                string? imageUrl = null;

                if (item.TryGetProperty("b64_json", out var b64))
                {
                    var bytes = Convert.FromBase64String(b64.GetString()!);
                    using var ms = new MemoryStream(bytes);
                    bitmap = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                }
                else if (item.TryGetProperty("url", out var url))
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

                if (bitmap != null)
                {
                    var generated = new GeneratedImage
                    {
                        Prompt = prompt,
                        ImageSource = bitmap,
                        ImageUrl = imageUrl
                    };
                    Images.Insert(0, generated);
                    if (i == 0) SelectedImage = generated;
                    generatedCount++;
                }
            }

            StatusText = $"Generated {generatedCount} image(s) at {_imageWidth}×{_imageHeight} ✓";
            _logger.LogInfo($"[ImageGen] {generatedCount} image(s) generated successfully ({_imageWidth}x{_imageHeight})", LogSource.Chat);
        }
        catch (HttpRequestException ex)
        {
            StatusText = $"❌ API error: {ex.Message}";
            _logger.LogError($"[ImageGen] API request failed: {ex.Message}", LogSource.Chat);
        }
        catch (JsonException ex)
        {
            StatusText = $"❌ Parse error: {ex.Message}";
            _logger.LogError($"[ImageGen] Failed to parse response: {ex.Message}", LogSource.Chat);
        }
        catch (Exception ex)
        {
            StatusText = $"❌ Error: {ex.Message}";
            _logger.LogError($"[ImageGen] Unexpected error: {ex.Message}", LogSource.Chat, ex.StackTrace);
        }
        finally
        {
            IsGenerating = false;
            OnPropertyChanged(nameof(TokenDisplay));
        }
    }
}
