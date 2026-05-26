using System;
using System.Collections.Generic;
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

public class ImageGenModelOption
{
    public string DisplayName { get; set; } = "";
    public string ModelId { get; set; } = "";
}

public class ImageGenViewModel : ViewModelBase, IDisposable
{
    private const int MaxImages = 50;

    private readonly AppConfig _config;
    private readonly ConsoleLogger _logger;
    private readonly HttpClient _httpClient;
    private CancellationTokenSource? _generationCts;

    private string _inputText = string.Empty;
    private string _negativePrompt = string.Empty;
    private bool _isGenerating;
    private double _zoomLevel = 1.0;
    private GeneratedImage? _selectedImage;
    private string _statusText = string.Empty;
    private string _aspectRatio;
    private int _imageWidth;
    private int _imageHeight;
    private int _numImages;
    private int _estimatedTokens;
    private double _estimatedCost;

    public ObservableCollection<ChatMessage> Messages { get; } = new();
    public ObservableCollection<GeneratedImage> Images { get; } = new();

    public bool HasImages => Images.Count > 0;
    public bool ShowPlaceholder => !HasImages && !IsGenerating;

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value))
            {
                CommandManager.InvalidateRequerySuggested();
                UpdateEstimatedTokens();
            }
        }
    }

    public string NegativePrompt
    {
        get => _negativePrompt;
        set
        {
            if (SetProperty(ref _negativePrompt, value))
            {
                _config.ImageGenNegativePrompt = value;
                UpdateEstimatedTokens();
            }
        }
    }

    public bool IsGenerating
    {
        get => _isGenerating;
        set
        {
            if (SetProperty(ref _isGenerating, value))
            {
                CommandManager.InvalidateRequerySuggested();
                OnPropertyChanged(nameof(ShowPlaceholder));
            }
        }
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
            {
                _config.ImageGenAspectRatio = value;
                ApplyAspectRatio(value);
            }
        }
    }

    public int ImageWidth
    {
        get => _imageWidth;
        set
        {
            var clamped = Math.Clamp(value, 256, 2048);
            if (SetProperty(ref _imageWidth, clamped))
            {
                _config.ImageGenWidth = clamped;
                UpdateEstimatedTokens();
            }
        }
    }

    public int ImageHeight
    {
        get => _imageHeight;
        set
        {
            var clamped = Math.Clamp(value, 256, 2048);
            if (SetProperty(ref _imageHeight, clamped))
            {
                _config.ImageGenHeight = clamped;
                UpdateEstimatedTokens();
            }
        }
    }

    public int NumImages
    {
        get => _numImages;
        set
        {
            var clamped = Math.Clamp(value, 1, 4);
            if (SetProperty(ref _numImages, clamped))
            {
                _config.ImageGenNumImages = clamped;
                UpdateEstimatedTokens();
            }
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
    public ICommand CancelGenerationCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand ZoomResetCommand { get; }
    public ICommand ClearImagesCommand { get; }

    public List<string> AspectRatioOptions { get; } = new() { "1:1", "16:9", "9:16", "4:3", "3:4", "3:2", "2:3" };

    public List<ImageGenModelOption> ImageGenModels { get; } = new()
    {
        new() { DisplayName = "Qwen Image", ModelId = "qwen-image" },
        new() { DisplayName = "Qwen Image 2512", ModelId = "qwen-image-2512" },
        new() { DisplayName = "FLUX.2 Klein 4B", ModelId = "flux.2-klein-4b" },
        new() { DisplayName = "SD 3.5 Large", ModelId = "stabilityai/stable-diffusion-3.5-large" },
        new() { DisplayName = "FLUX.1 Schnell", ModelId = "black-forest-labs/flux.1-schnell" },
        new() { DisplayName = "FLUX.1 Dev", ModelId = "black-forest-labs/flux.1-dev" },
    };

    public ImageGenModelOption? SelectedModelOption
    {
        get => ImageGenModels.FirstOrDefault(m => m.ModelId == _config.NvidiaImageGenModel);
        set
        {
            if (value != null && _config.NvidiaImageGenModel != value.ModelId)
            {
                _config.NvidiaImageGenModel = value.ModelId;
                OnPropertyChanged();
            }
        }
    }

    public ImageGenViewModel(AppConfig config, ConsoleLogger logger)
    {
        try
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClient = new HttpClient();

            GenerateCommand = new RelayCommand(Generate, () => !string.IsNullOrWhiteSpace(InputText) && !IsGenerating);
            CancelGenerationCommand = new RelayCommand(CancelGeneration, () => IsGenerating);
            ZoomInCommand = new RelayCommand(() => ZoomLevel += 0.25);
            ZoomOutCommand = new RelayCommand(() => ZoomLevel -= 0.25);
            ZoomResetCommand = new RelayCommand(() => ZoomLevel = 1.0);
            ClearImagesCommand = new RelayCommand(ClearImages);

            Images.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasImages));
                OnPropertyChanged(nameof(ShowPlaceholder));
            };

            // Load persisted defaults from config
            _numImages = _config.ImageGenNumImages;
            _negativePrompt = _config.ImageGenNegativePrompt;
            _aspectRatio = _config.ImageGenAspectRatio ?? "16:9";
            ApplyAspectRatio(_aspectRatio);

            OnPropertyChanged(nameof(ImageWidth));
            OnPropertyChanged(nameof(ImageHeight));
            OnPropertyChanged(nameof(NumImages));
            OnPropertyChanged(nameof(AspectRatio));
            OnPropertyChanged(nameof(NegativePrompt));
            OnPropertyChanged(nameof(SelectedModelOption));

            _logger.LogInfo("ImageGenViewModel initialized (HD default, 16:9)", LogSource.ImageGen);
        }
        catch (Exception ex)
        {
            logger?.LogError($"ImageGenViewModel constructor failed: {ex.Message}", LogSource.System, ex.StackTrace);
            throw;
        }
    }

    public void EnsureOverlayHidden()
    {
        if (!_isGenerating)
        {
            OnPropertyChanged(nameof(IsGenerating));
        }
    }

    private void ClearImages()
    {
        Images.Clear();
        SelectedImage = null;
        StatusText = "Images cleared";
        _logger.LogInfo("[ImageGen] 🗑️ All images cleared", LogSource.ImageGen);
    }

    private void CancelGeneration()
    {
        _generationCts?.Cancel();
        StatusText = "⏹️ Generation cancelled";
        _logger.LogInfo("[ImageGen] ⏹️ Generation cancelled by user", LogSource.ImageGen);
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
        _logger.LogInfo($"[ImageGen] 🚀 Generate button clicked", LogSource.ImageGen);

        var prompt = InputText.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            StatusText = "❌ Enter a prompt first!";
            _logger.LogError("[ImageGen] Aborting: empty prompt", LogSource.ImageGen);
            return;
        }

        if (string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
        {
            StatusText = "❌ NVIDIA API Key is not set. Go to Options tab to configure.";
            _logger.LogError("[ImageGen] Aborting: empty API key", LogSource.ImageGen);
            OnPropertyChanged(nameof(TokenDisplay));
            return;
        }

        _generationCts?.Cancel();
        _generationCts?.Dispose();
        _generationCts = new CancellationTokenSource();
        var ct = _generationCts.Token;

        try
        {
            _logger.LogInfo($"[ImageGen] Prompt: \"{prompt}\" | Model: {_config.NvidiaImageGenModel} | Size: {_imageWidth}x{_imageHeight} | Count: {_numImages} | Negative: {(string.IsNullOrWhiteSpace(NegativePrompt) ? "no" : "yes")}", LogSource.ImageGen);

            StatusText = "";
            IsGenerating = true;
            OnPropertyChanged(nameof(TokenDisplay));

            var apiUrl = $"{_config.NvidiaImageGenBaseUrl}/images/generations";
            _logger.LogInfo($"[ImageGen] POST {apiUrl}", LogSource.ImageGen);

            using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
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
            var bodyJson = JsonSerializer.Serialize(body);
            request.Content = new StringContent(bodyJson, System.Text.Encoding.UTF8, "application/json");

            _logger.LogInfo($"[ImageGen] Request body: {bodyJson}", LogSource.ImageGen);

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
            ct.ThrowIfCancellationRequested();
            _logger.LogInfo($"[ImageGen] HTTP {(int)response.StatusCode} {response.ReasonPhrase}", LogSource.ImageGen);

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            ct.ThrowIfCancellationRequested();
            _logger.LogInfo($"[ImageGen] Response received ({json.Length} chars)", LogSource.ImageGen);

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
                    var b64String = b64.GetString();
                    if (b64String == null) continue;
                    var bytes = Convert.FromBase64String(b64String);
                    using var ms = new MemoryStream(bytes);
                    bitmap = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                }
                else if (item.TryGetProperty("url", out var url))
                {
                    imageUrl = url.GetString();
                    using var imgResponse = await _httpClient.GetAsync(imageUrl, ct);
                    ct.ThrowIfCancellationRequested();
                    imgResponse.EnsureSuccessStatusCode();
                    using var imgStream = await imgResponse.Content.ReadAsStreamAsync();
                    using var ms = new MemoryStream();
                    await imgStream.CopyToAsync(ms, ct);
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

                // Cap collection to prevent unbounded memory growth
                while (Images.Count > MaxImages)
                {
                    var oldest = Images[^1];
                    oldest.ImageSource = null;
                    Images.RemoveAt(Images.Count - 1);
                }

            _logger.LogInfo($"[ImageGen] Parsed {generatedCount} image(s) from response", LogSource.ImageGen);
            StatusText = $"Generated {generatedCount} image(s) at {_imageWidth}×{_imageHeight} ✓";
            _logger.LogInfo($"[ImageGen] ✅ {generatedCount} image(s) generated successfully ({_imageWidth}x{_imageHeight})", LogSource.ImageGen);
        }
        catch (OperationCanceledException)
        {
            StatusText = "⏹️ Generation cancelled";
            _logger.LogInfo("[ImageGen] ⏹️ Generation cancelled via token", LogSource.ImageGen);
        }
        catch (HttpRequestException ex)
        {
            StatusText = $"❌ API error: {ex.Message}";
            _logger.LogError($"[ImageGen] 💥 API request failed: {ex.Message}", LogSource.ImageGen);
        }
        catch (JsonException ex)
        {
            StatusText = $"❌ Parse error: {ex.Message}";
            _logger.LogError($"[ImageGen] 💥 Failed to parse response: {ex.Message}", LogSource.ImageGen);
        }
        catch (Exception ex)
        {
            StatusText = $"❌ Error: {ex.Message}";
            _logger.LogError($"[ImageGen] 💥 Unexpected error: {ex.Message}", LogSource.ImageGen, ex.StackTrace);
        }
        finally
        {
            IsGenerating = false;
            OnPropertyChanged(nameof(TokenDisplay));
        }
    }

    public void Dispose()
    {
        _generationCts?.Cancel();
        _generationCts?.Dispose();
        _httpClient?.Dispose();
    }
}
