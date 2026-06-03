using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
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

public enum ImageGenProtocol
{
    NVCF,
    Gemini
}

public class ImageGenModelOption
{
    public string DisplayName { get; set; } = "";
    public string ModelId { get; set; } = "";
    public ImageGenProtocol Protocol { get; set; }
}

public class ImageGenViewModel : ViewModelBase, IDisposable
{
    private const int MaxImages = 50;

    private readonly AppConfig _config;
    private readonly ConsoleLogger _logger;
    private readonly HttpClient _httpClient;
    private CancellationTokenSource? _generationCts;
    private readonly RelayCommand _generateCommand;
    private readonly RelayCommand _cancelCommand;
    private int _refreshBusy;

    public List<string> AvailableProviders { get; } = new() { "NVIDIA", "Gemini" };

    private string _inputText = string.Empty;
    private string _negativePrompt = string.Empty;
    private bool _isGenerating;
    private double _zoomLevel = 1.0;
    private GeneratedImage? _selectedImage;
    private string _statusText = string.Empty;
    private string _aspectRatio = string.Empty;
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
                _generateCommand.NotifyCanExecuteChanged();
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
                _generateCommand.NotifyCanExecuteChanged();
                _cancelCommand.NotifyCanExecuteChanged();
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

    public string SelectedProvider
    {
        get => _config.ImageGenProvider;
        set
        {
            if (_config.ImageGenProvider != value)
            {
                _config.ImageGenProvider = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowGeminiFields));
                RefreshModelsForProvider();
            }
        }
    }

    public bool ShowGeminiFields => _config.ImageGenProvider == "Gemini";

    public string GeminiApiKey
    {
        get => _config.GeminiApiKey;
        set
        {
            if (_config.GeminiApiKey != value)
            {
                _config.GeminiApiKey = value;
                OnPropertyChanged();
            }
        }
    }

    public string SelectedImageGenModel
    {
        get => _config.ImageGenProvider == "Gemini" ? _config.GeminiImageGenModel : _config.NvidiaImageGenModel;
        set
        {
            if (_config.ImageGenProvider == "Gemini")
            {
                if (_config.GeminiImageGenModel != value)
                {
                    _config.GeminiImageGenModel = value;
                    OnPropertyChanged();
                }
            }
            else
            {
                if (_config.NvidiaImageGenModel != value)
                {
                    _config.NvidiaImageGenModel = value;
                    OnPropertyChanged();
                }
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

    public ObservableCollection<ImageGenModelOption> ImageGenModels { get; } = new();

    public ImageGenModelOption? SelectedModelOption
    {
        get
        {
            var modelId = _config.ImageGenProvider == "Gemini"
                ? _config.GeminiImageGenModel
                : _config.NvidiaImageGenModel;
            return ImageGenModels.FirstOrDefault(m => m.ModelId == modelId);
        }
        set
        {
            var modelId = value?.ModelId ?? ImageGenModels.FirstOrDefault()?.ModelId ?? "gemini-2.5-flash";
            if (_config.ImageGenProvider == "Gemini")
            {
                if (_config.GeminiImageGenModel != modelId)
                {
                    _config.GeminiImageGenModel = modelId;
                    OnPropertyChanged();
                }
            }
            else
            {
                if (_config.NvidiaImageGenModel != modelId)
                {
                    _config.NvidiaImageGenModel = modelId;
                    OnPropertyChanged();
                }
            }
        }
    }

    private static List<ImageGenModelOption> GetFallbackModels()
    {
        return new()
        {
            new() { DisplayName = "Qwen Image", ModelId = "qwen/qwen-image", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "Qwen Image 2512", ModelId = "qwen/qwen-image-2512", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "FLUX.2 Klein 4B", ModelId = "black-forest-labs/flux.2-klein-4b", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "FLUX.1 Dev", ModelId = "black-forest-labs/flux.1-dev", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "FLUX.1 Schnell", ModelId = "black-forest-labs/flux.1-schnell", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "SD 3 Medium", ModelId = "stabilityai/stable-diffusion-3-medium", Protocol = ImageGenProtocol.NVCF },
            new() { DisplayName = "SD XL", ModelId = "stabilityai/stable-diffusion-xl", Protocol = ImageGenProtocol.NVCF },
        };
    }

    private static List<ImageGenModelOption> GetGeminiModels()
    {
        return new()
        {
            new() { DisplayName = "Gemini 2.5 Flash", ModelId = "gemini-2.5-flash", Protocol = ImageGenProtocol.Gemini },
            new() { DisplayName = "Gemini 2.0 Flash Imagen", ModelId = "gemini-2.0-flash-exp-image-generation", Protocol = ImageGenProtocol.Gemini },
        };
    }

    private void RefreshModelsForProvider()
    {
        ImageGenModels.Clear();
        if (_config.ImageGenProvider == "Gemini")
        {
            foreach (var m in GetGeminiModels())
                ImageGenModels.Add(m);
            if (ImageGenModels.All(m => m.ModelId != _config.GeminiImageGenModel))
                _config.GeminiImageGenModel = ImageGenModels.FirstOrDefault()?.ModelId ?? "gemini-2.5-flash";
        }
        else
        {
            foreach (var m in GetFallbackModels())
                ImageGenModels.Add(m);
            var saved = _config.NvidiaImageGenModel;
            var migrated = saved switch
            {
                "qwen-image" => "qwen/qwen-image",
                "qwen-image-2512" => "qwen/qwen-image-2512",
                "flux.2-klein-4b" => "black-forest-labs/flux.2-klein-4b",
                _ => saved
            };
            if (migrated != saved)
                _config.NvidiaImageGenModel = migrated;
            if (ImageGenModels.All(m => m.ModelId != migrated))
                _config.NvidiaImageGenModel = ImageGenModels.FirstOrDefault()?.ModelId ?? "qwen/qwen-image";
        }
        OnPropertyChanged(nameof(SelectedModelOption));
    }

    public ImageGenViewModel(AppConfig config, ConsoleLogger logger)
    {
        try
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClient = new HttpClient();

            _generateCommand = new RelayCommand(Pipeline_Generate, () => !string.IsNullOrWhiteSpace(InputText) && !IsGenerating);
            _cancelCommand = new RelayCommand(CancelGeneration, () => IsGenerating);
            GenerateCommand = _generateCommand;
            CancelGenerationCommand = _cancelCommand;
            ZoomInCommand = new RelayCommand(() => ZoomLevel += 0.25);
            ZoomOutCommand = new RelayCommand(() => ZoomLevel -= 0.25);
            ZoomResetCommand = new RelayCommand(() => ZoomLevel = 1.0);
            ClearImagesCommand = new RelayCommand(ClearImages);

            RefreshModelsForProvider();

            CommandManager.InvalidateRequerySuggested();

            Images.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasImages));
                OnPropertyChanged(nameof(ShowPlaceholder));
            };

            NumImages = _config.ImageGenNumImages;
            NegativePrompt = _config.ImageGenNegativePrompt;
            AspectRatio = string.IsNullOrEmpty(_config.ImageGenAspectRatio) ? "16:9" : _config.ImageGenAspectRatio;

            OnPropertyChanged(nameof(ImageWidth));
            OnPropertyChanged(nameof(ImageHeight));
            OnPropertyChanged(nameof(NumImages));
            OnPropertyChanged(nameof(AspectRatio));
            OnPropertyChanged(nameof(NegativePrompt));
            OnPropertyChanged(nameof(SelectedModelOption));

            _logger.LogInfo($"[ImageGen] Init | Model={_config.NvidiaImageGenModel} BaseUrl={_config.NvidiaImageGenBaseUrl} | {ImageGenModels.Count} fallback models", LogSource.ImageGen);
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
        _logger.LogInfo("[ImageGen] All images cleared", LogSource.ImageGen);
    }

    private void CancelGeneration()
    {
        _generationCts?.Cancel();
        StatusText = "Cancelled";
        _logger.LogInfo("[ImageGen] Generation cancelled by user", LogSource.ImageGen);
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

    private static readonly string DebugLogPath = System.IO.Path.Combine(@"C:\Code\gnarshredder", "gshred-imggen-debug.log");

    private void DebugLog(string msg)
    {
        try
        {
            var line = $"[{DateTime.Now:HH:mm:ss.fff}] {msg}{Environment.NewLine}";
            System.IO.File.AppendAllText(DebugLogPath, line);
            System.Diagnostics.Debug.WriteLine(line.TrimEnd());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DebugLog failed: {ex.Message}");
        }
    }

    public async Task DawnPatrol_RefreshModelsAsync()
    {
        if (Interlocked.CompareExchange(ref _refreshBusy, 1, 0) != 0)
            return;

        try
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(RefreshModelsForProvider);

            _logger.LogInfo($"[ImageGen] Model list refreshed: {ImageGenModels.Count} models ({_config.ImageGenProvider})", LogSource.ImageGen);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[ImageGen] Model refresh failed: {ex.Message}", LogSource.ImageGen);
        }
        finally
        {
            Interlocked.Exchange(ref _refreshBusy, 0);
        }
    }

    private async void Pipeline_Generate()
    {
        StatusText = "";

        try
        {
            var prompt = InputText.Trim();
            if (string.IsNullOrWhiteSpace(prompt))
            {
                StatusText = "Enter a prompt first!";
                return;
            }

            if (_config.ImageGenProvider == "Gemini")
            {
                if (string.IsNullOrWhiteSpace(_config.GeminiApiKey))
                {
                    StatusText = "Gemini API Key is not set. Go to Options tab to configure.";
                    return;
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
                {
                    StatusText = "NVIDIA API Key is not set. Go to Options tab to configure.";
                    return;
                }
            }

            _generationCts?.Cancel();
            _generationCts?.Dispose();
            _generationCts = new CancellationTokenSource();
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(_config.ImageGenTimeoutSeconds));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_generationCts.Token, timeoutCts.Token);
            var ct = linkedCts.Token;
            var startTime = DateTime.UtcNow;

            var modelName = SelectedModelOption?.DisplayName ?? _config.NvidiaImageGenModel;

            _logger.LogInfo($"[ImageGen] {modelName} | {_imageWidth}x{_imageHeight} | {_numImages} images | prompt:\"{prompt}\" ({prompt.Length} chars)", LogSource.ImageGen);

            IsGenerating = true;
            OnPropertyChanged(nameof(TokenDisplay));

            try
            {
                var images = _config.ImageGenProvider == "Gemini"
                    ? await Pipeline_GenerateGemini(prompt, ct, startTime)
                    : await Pipeline_GenerateNVCF(prompt, ct, startTime);

                ct.ThrowIfCancellationRequested();

                foreach (var img in images)
                    Images.Insert(0, img);
                if (images.Count > 0)
                    SelectedImage = images[0];

                while (Images.Count > MaxImages)
                {
                    var oldest = Images[^1];
                    oldest.ImageSource = null;
                    Images.RemoveAt(Images.Count - 1);
                }

                // Auto-save
                if (_config.ImageGenAutoSave && !string.IsNullOrWhiteSpace(_config.ImageGenOutputPath) && images.Count > 0)
                {
                    try
                    {
                        System.IO.Directory.CreateDirectory(_config.ImageGenOutputPath);
                        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                        for (int i = 0; i < images.Count; i++)
                        {
                            var src = images[i].ImageSource;
                            if (src == null) continue;
                            var safePrompt = string.Join("_", prompt.Split(Path.GetInvalidFileNameChars()));
                            if (safePrompt.Length > 50) safePrompt = safePrompt[..50];
                            if (string.IsNullOrWhiteSpace(safePrompt)) safePrompt = "img";
                            var filePath = System.IO.Path.Combine(_config.ImageGenOutputPath, $"{timestamp}_{safePrompt}_{i}.png");
                            using var fileStream = new FileStream(filePath, FileMode.Create);
                            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(src));
                            encoder.Save(fileStream);
                            _logger.LogInfo($"[ImageGen] Auto-saved: {filePath}", LogSource.ImageGen);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"[ImageGen] Auto-save failed: {ex.Message}", LogSource.ImageGen);
                    }
                }

                var totalElapsed = (DateTime.UtcNow - startTime).TotalSeconds;
                _logger.LogInfo($"[ImageGen] {images.Count} images @ {_imageWidth}x{_imageHeight} | Total: {totalElapsed:F1}s", LogSource.ImageGen);
                StatusText = $"Generated {images.Count} image(s) at {_imageWidth}x{_imageHeight}";
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;
                StatusText = $"Request timed out after {elapsed:F0}s";
                _logger.LogWarning($"[ImageGen] Timed out after {elapsed:F0}s", LogSource.ImageGen);
            }
            catch (OperationCanceledException)
            {
                StatusText = "Cancelled";
                _logger.LogInfo("[ImageGen] Cancelled by user", LogSource.ImageGen);
            }
            catch (HttpRequestException ex)
            {
                StatusText = $"API error: {ex.Message}";
                _logger.LogError($"[ImageGen] API request failed: {ex.Message}", LogSource.ImageGen);
            }
            catch (JsonException ex)
            {
                StatusText = $"Parse error: {ex.Message}";
                _logger.LogError($"[ImageGen] Failed to parse response: {ex.Message}", LogSource.ImageGen);
            }
            catch (Exception ex)
            {
                StatusText = $"Error: {ex.Message}";
                _logger.LogError($"[ImageGen] {ex.GetType().Name}: {ex.Message}", LogSource.ImageGen);
            }
            finally
            {
                IsGenerating = false;
                OnPropertyChanged(nameof(TokenDisplay));
            }
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
        }
    }

    private async Task<List<GeneratedImage>> Pipeline_GenerateNVCF(string prompt, CancellationToken ct, DateTime startTime)
    {
        var modelId = _config.NvidiaImageGenModel;
        var modelName = modelId.Split('/').Last();
        var publisher = modelId.Split('/').First();
        var apiUrl = $"https://ai.api.nvidia.com/v1/genai/{publisher}/{modelName}";
        DebugLog($"NVCF url={apiUrl}");

        var isFast = modelId.Contains("schnell", StringComparison.OrdinalIgnoreCase)
                   || modelId.Contains("klein", StringComparison.OrdinalIgnoreCase);
        var isBFL = publisher == "black-forest-labs";
        var isStability = publisher == "stabilityai";

        // FLUX models reject height=756; clamp to nearest allowed value or use 1024
        var width = _imageWidth;
        var height = _imageHeight;
        if (isBFL)
        {
            int[] allowed = { 768, 832, 896, 960, 1024, 1088, 1152, 1216, 1280, 1344 };
            height = allowed.OrderBy(h => Math.Abs(h - height)).First();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.NvidiaApiKey);

        if (isStability)
        {
            var body = new Dictionary<string, object?>
            {
                ["prompt"] = prompt,
                ["aspect_ratio"] = _aspectRatio,
                ["cfg_scale"] = 5,
                ["mode"] = "text-to-image",
                ["negative_prompt"] = string.IsNullOrWhiteSpace(NegativePrompt) ? null : NegativePrompt,
                ["output_format"] = "jpeg",
                ["seed"] = 0,
                ["steps"] = 50
            };
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }
        else
        {
            var body = new Dictionary<string, object>
            {
                ["prompt"] = prompt,
                ["width"] = isFast ? 1024 : width,
                ["height"] = isFast ? 1024 : height,
                ["cfg_scale"] = isFast ? 0 : 5,
                ["samples"] = isFast || isBFL ? 1 : _numImages,
                ["seed"] = 0,
                ["steps"] = isFast ? 4 : 50
            };
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        }

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        ct.ThrowIfCancellationRequested();

        var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            DebugLog($"NVCF API error: {errorBody}");
            throw new HttpRequestException($"{(int)response.StatusCode}: {errorBody}");
        }

        var json = await response.Content.ReadAsStringAsync(ct);
        ct.ThrowIfCancellationRequested();

        _logger.LogInfo($"[ImageGen] POST {apiUrl} → {(int)response.StatusCode} in {elapsed:F1}s | body:{json.Length} chars", LogSource.ImageGen);
        DebugLog($"NVCF response: {json.Length} chars | preview: {json[..Math.Min(500, json.Length)]}");
        DebugLog($"NVCF response keys: {string.Join(", ", System.Text.Json.JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name))}");

        return await ParseNVCFResponse(json, prompt, ct);
    }

    private async Task<List<GeneratedImage>> ParseNVCFResponse(string json, string prompt, CancellationToken ct)
    {
        var images = new List<GeneratedImage>();

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Strategy 1: data[].b64_json (generic NVIDIA format)
            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in data.EnumerateArray())
                {
                    if (item.TryGetProperty("b64_json", out var b64) && b64.ValueKind == JsonValueKind.String)
                    {
                        var bmp = DecodeBase64ToBitmap(b64.GetString());
                        if (bmp != null)
                            images.Add(new GeneratedImage { Prompt = prompt, ImageSource = bmp });
                    }
                }
                if (images.Count > 0) return images;

                // Strategy 2: data[].url (FLUX NVCF often returns URLs)
                foreach (var item in data.EnumerateArray())
                {
                    if (item.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
                    {
                        var urlStr = url.GetString();
                        if (!string.IsNullOrWhiteSpace(urlStr))
                        {
                            try
                            {
                                using var imgResponse = await _httpClient.GetAsync(urlStr, ct);
                                if (imgResponse.IsSuccessStatusCode)
                                {
                                    using var imgStream = await imgResponse.Content.ReadAsStreamAsync(ct);
                                    using var ms = new MemoryStream();
                                    await imgStream.CopyToAsync(ms, ct);
                                    ms.Position = 0;
                                    var image = new BitmapImage();
                                    image.BeginInit();
                                    image.CacheOption = BitmapCacheOption.OnLoad;
                                    image.StreamSource = ms;
                                    image.EndInit();
                                    image.Freeze();
                                    images.Add(new GeneratedImage { Prompt = prompt, ImageSource = image, ImageUrl = urlStr });
                                }
                            }
                            catch (Exception ex)
                            {
                                DebugLog($"Image download error for {urlStr}: {ex.Message}");
                            }
                        }
                    }
                }
                if (images.Count > 0) return images;
            }

            // Strategy 3: root "images" array (FLUX NVCF: {"images": ["base64...", ...]})
            if (root.TryGetProperty("images", out var imagesArr) && imagesArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var img in imagesArr.EnumerateArray())
                {
                    if (img.ValueKind == JsonValueKind.String)
                    {
                        var bmp = DecodeBase64ToBitmap(img.GetString());
                        if (bmp != null)
                            images.Add(new GeneratedImage { Prompt = prompt, ImageSource = bmp });
                    }
                }
                if (images.Count > 0) return images;
            }

            // Strategy 4: root "image" field (Stability AI NVCF)
            if (root.TryGetProperty("image", out var imageField) && imageField.ValueKind == JsonValueKind.String)
            {
                var bmp = DecodeBase64ToBitmap(imageField.GetString());
                if (bmp != null)
                {
                    images.Add(new GeneratedImage { Prompt = prompt, ImageSource = bmp });
                    return images;
                }
            }

            // Strategy 5: whole response body as raw base64
            var raw = json.Trim().Trim('"');
            if (raw.Length > 100)
            {
                var bmp = DecodeBase64ToBitmap(raw);
                if (bmp != null)
                {
                    images.Add(new GeneratedImage { Prompt = prompt, ImageSource = bmp });
                }
            }
        }
        catch (Exception ex)
        {
            DebugLog($"NVCF parse error: {ex.Message}");
        }

        return images;
    }

    private async Task<List<GeneratedImage>> Pipeline_GenerateGemini(string prompt, CancellationToken ct, DateTime startTime)
    {
        var modelId = _config.GeminiImageGenModel;
        var apiKey = _config.GeminiApiKey;
        var apiUrl = $"https://generativelanguage.googleapis.com/v1beta/models/{modelId}:generateContent?key={apiKey}";

        DebugLog($"Gemini url={apiUrl.Split('?')[0]}?key=***");

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = prompt } }
                }
            },
            generationConfig = new
            {
                temperature = 1.0,
                candidateCount = 1
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
        request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
        ct.ThrowIfCancellationRequested();

        var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            DebugLog($"Gemini API error: {errorBody}");
            throw new HttpRequestException($"{(int)response.StatusCode}: {errorBody}");
        }

        var json = await response.Content.ReadAsStringAsync(ct);
        ct.ThrowIfCancellationRequested();

        _logger.LogInfo($"[ImageGen] Gemini {modelId} → 200 in {elapsed:F1}s | body:{json.Length} chars", LogSource.ImageGen);
        DebugLog($"Gemini response: {json.Length} chars | preview: {json[..Math.Min(500, json.Length)]}");

        return ParseGeminiResponse(json, prompt, ct);
    }

    private List<GeneratedImage> ParseGeminiResponse(string json, string prompt, CancellationToken ct)
    {
        var images = new List<GeneratedImage>();

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
            {
                if (root.TryGetProperty("promptFeedback", out var feedback) &&
                    feedback.TryGetProperty("blockReason", out var br))
                {
                    var reason = br.GetString();
                    DebugLog($"Gemini blocked: {reason}");
                    StatusText = $"Gemini blocked: {reason}";
                }
                else
                {
                    DebugLog("Gemini: no candidates array in response");
                }
                return images;
            }

            foreach (var candidate in candidates.EnumerateArray())
            {
                if (!candidate.TryGetProperty("content", out var content))
                    continue;
                if (!content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("inlineData", out var inlineData))
                    {
                        var mimeType = inlineData.TryGetProperty("mimeType", out var mt) ? mt.GetString() : "";
                        if (!string.IsNullOrWhiteSpace(mimeType) && mimeType.StartsWith("image/"))
                        {
                            var b64 = inlineData.GetProperty("data").GetString();
                            var bmp = DecodeBase64ToBitmap(b64);
                            if (bmp != null)
                                images.Add(new GeneratedImage { Prompt = prompt, ImageSource = bmp });
                        }
                    }
                    if (part.TryGetProperty("text", out var text))
                    {
                        var textContent = text.GetString();
                        if (!string.IsNullOrWhiteSpace(textContent))
                            DebugLog($"Gemini text part: {textContent[..Math.Min(200, textContent.Length)]}");
                    }
                }
            }

            if (images.Count == 0)
                DebugLog("Gemini: no image data found in candidates");
        }
        catch (HttpRequestException) { throw; }
        catch (Exception ex)
        {
            DebugLog($"Gemini parse error: {ex.Message}");
        }

        return images;
    }

    private static BitmapSource? DecodeBase64ToBitmap(string? b64String)
    {
        if (string.IsNullOrWhiteSpace(b64String))
            return null;
        try
        {
            var bytes = Convert.FromBase64String(b64String);
            var image = new BitmapImage();
            using (var ms = new MemoryStream(bytes))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = ms;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _generationCts?.Cancel();
        _generationCts?.Dispose();
        _httpClient?.Dispose();
    }
}
