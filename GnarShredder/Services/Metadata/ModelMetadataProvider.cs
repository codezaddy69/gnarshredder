using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;
using GnarShredder.Services.Caching;
using OpenAI;
using OpenAI.Models;

namespace GnarShredder.Services.Metadata;

/// <summary>
/// Provides model metadata by enriching API responses with comprehensive information.
/// Uses ModelCache singleton for efficient caching and reduced API calls.
/// </summary>
public class ModelMetadataProvider
{
    private readonly ModelCache _cache = ModelCache.Instance;
    private readonly HttpClient? _httpClient;

    /// <summary>
    /// Initializes a new ModelMetadataProvider with an optional HttpClient for custom configuration.
    /// </summary>
    /// <param name="httpClient">Optional HttpClient. If not provided, uses default.</param>
    public ModelMetadataProvider(HttpClient? httpClient = null)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Gets all models, using cache if available.
    /// </summary>
    /// <param name="apiKey">NVIDIA API key</param>
    /// <param name="baseUrl">NVIDIA API base URL</param>
    /// <param name="showFreeOnly">Filter to free models only</param>
    /// <param name="maxModels">Maximum number of models to return</param>
    /// <param name="sortBy">Sort option: Alphabetical, NewestFirst, Owner</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of enriched ModelInfo objects</returns>
    public async Task<List<ModelInfo>> GetModelsAsync(
        string apiKey,
        string baseUrl,
        bool showFreeOnly = false,
        int maxModels = 100,
        string sortBy = "Alphabetical",
        CancellationToken cancellationToken = default)
    {
        // Apply a hard timeout (10 seconds) to avoid indefinite hangs when the API is unreachable.
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var linkedToken = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token).Token;

        return await _cache.GetModelsAsync(async () =>
        {
            var apiModels = await FetchFromApiAsync(apiKey, baseUrl, linkedToken);
            
            List<ModelInfo> enriched;
            if (apiModels.Count == 0)
            {
                // Use fallback for known free models
                enriched = GetKnownFreeModels();
            }
            else
            {
                enriched = apiModels.Select(EnrichModel).ToList();
            }

            // Apply filtering
            if (showFreeOnly)
            {
                enriched = enriched.Where(m => m.IsFree).ToList();
            }

            // Apply sorting
            enriched = sortBy switch
            {
                "NewestFirst" => enriched.OrderByDescending(m => m.CreatedAt).ToList(),
                "Owner" => enriched.OrderBy(m => m.Owner).ThenBy(m => m.Id).ToList(),
                _ => enriched.OrderBy(m => m.Id).ToList() // Alphabetical
            };

            return enriched.Take(maxModels).ToList();
        });
    }

    /// <summary>
    /// Fetches raw models from the NVIDIA API.
    /// </summary>
        private async Task<List<OpenAIModel>> FetchFromApiAsync(
            string apiKey,
            string baseUrl,
            CancellationToken cancellationToken)
        {
            try
            {
                var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(baseUrl) };
                var client = new OpenAIClient(new System.ClientModel.ApiKeyCredential(apiKey), clientOptions);
                
                var response = await client.GetOpenAIModelClient().GetModelsAsync(cancellationToken);
                var models = response.Value.ToList();

                if (models.Count == 0)
                {
                    // Return empty list - fallback will be handled by caller with GetKnownFreeModels()
                    return new List<OpenAIModel>();
                }

                return models;
            }
            catch (TaskCanceledException)
            {
                // Timeout or explicit cancellation – treat as no data, fallback to free models.
                System.Diagnostics.Debug.WriteLine("[ModelMetadata] API fetch timed out.");
                return new List<OpenAIModel>();
            }
            catch (Exception ex)
            {
                // Other errors – fallback to empty list.
                System.Diagnostics.Debug.WriteLine($"[ModelMetadata] API fetch failed: {ex.Message}");
                return new List<OpenAIModel>();
            }
        }

    /// <summary>
    /// Creates a list of ModelInfo from known free models (fallback when API unavailable).
    /// </summary>
    public List<ModelInfo> GetKnownFreeModels()
    {
        return AppConfig.KnownFreeModelIds
            .Select(id => EnrichModelFromKnown(id))
            .ToList();
    }

    /// <summary>
    /// Creates a ModelInfo from a known model ID (without API call).
    /// </summary>
    private ModelInfo EnrichModelFromKnown(string modelId)
    {
        var metadata = GetKnownMetadata(modelId);
        
        return new ModelInfo(
            Id: modelId,
            DisplayName: metadata.DisplayName ?? GenerateDisplayName(modelId),
            Owner: metadata.Owner ?? ExtractOwner(modelId),
            Description: metadata.Description ?? $"Model: {modelId}",
            CreatedAt: DateTime.UtcNow,
            ModelFamily: metadata.ModelFamily ?? ExtractFamily(modelId),
            Modality: metadata.Modality ?? "Text",
            ContextLength: metadata.ContextLength,
            MaxOutputTokens: metadata.MaxOutputTokens,
            IsFree: true,
            PricingTier: "Free",
            SupportsTools: metadata.SupportsTools,
            SupportsVision: metadata.SupportsVision,
            Tags: metadata.Tags ?? Array.Empty<string>(),
            IsFavorite: false,
            LastUsed: null,
            UsageCount: 0
        );
    }

    /// <summary>
    /// Enriches a raw API model with comprehensive metadata.
    /// </summary>
    public ModelInfo EnrichModel(OpenAIModel apiModel)
    {
        var metadata = GetKnownMetadata(apiModel.Id);
        
        return new ModelInfo(
            Id: apiModel.Id,
            DisplayName: metadata.DisplayName ?? GenerateDisplayName(apiModel.Id),
            Owner: metadata.Owner ?? ExtractOwner(apiModel.Id),
            Description: metadata.Description ?? GenerateDescription(apiModel),
            CreatedAt: apiModel.CreatedAt.DateTime,
            ModelFamily: metadata.ModelFamily ?? ExtractFamily(apiModel.Id),
            Modality: metadata.Modality ?? DetectModality(apiModel),
            ContextLength: metadata.ContextLength,
            MaxOutputTokens: metadata.MaxOutputTokens,
            IsFree: AppConfig.KnownFreeModelIds.Contains(apiModel.Id),
            PricingTier: metadata.IsFree ? "Free" : "Standard",
            SupportsTools: metadata.SupportsTools,
            SupportsVision: metadata.SupportsVision,
            Tags: metadata.Tags ?? Array.Empty<string>(),
            IsFavorite: false,
            LastUsed: null,
            UsageCount: 0
        );
    }

    /// <summary>
    /// Gets known metadata for well-known models.
    /// Returns default metadata for unknown models.
    /// </summary>
    private static ModelMetadata GetKnownMetadata(string modelId)
    {
        return KnownModels.GetOrDefault(modelId, ModelMetadata.Default);
    }

    /// <summary>
    /// Extracts owner from model ID (e.g., "meta/llama-3.1-70b" → "meta")
    /// </summary>
    private static string ExtractOwner(string modelId)
    {
        var parts = modelId.Split('/');
        return parts.Length > 1 ? parts[0] : "unknown";
    }

    /// <summary>
    /// Extracts family from model ID (e.g., "meta/llama-3.1-70b" → "Llama")
    /// </summary>
    private static string ExtractFamily(string modelId)
    {
        var owner = ExtractOwner(modelId);
        return owner.ToLowerInvariant() switch
        {
            "meta" => "Llama",
            "google" => "Gemma",
            "deepseek" => "DeepSeek",
            "nvidia" => "Nemotron",
            "mistralai" => "Mistral",
            "openai" => "GPT",
            "bytedance" => "Seed",
            "qwen" => "Qwen",
            "microsoft" => "Phi",
            _ => owner
        };
    }

    /// <summary>
    /// Detects modality from model ID patterns.
    /// </summary>
    private static string DetectModality(OpenAIModel model)
    {
        var id = model.Id.ToLowerInvariant();
        
        if (id.Contains("vision") || id.Contains("vl-") || id.Contains("-v-"))
            return "Multimodal";
        if (id.Contains("image") || id.Contains("sd-"))
            return "Image";
        if (id.Contains("audio") || id.Contains("speech"))
            return "Audio";
        if (id.Contains("video"))
            return "Video";
        
        return "Text";
    }

    /// <summary>
    /// Generates a display name from model ID.
    /// </summary>
    private static string GenerateDisplayName(string modelId)
    {
        var parts = modelId.Split('/');
        var name = parts.Length > 1 ? parts[1] : modelId;
        return name.Replace("-", " ").Replace("_", " ");
    }

    /// <summary>
    /// Generates a description based on model characteristics.
    /// </summary>
    private static string GenerateDescription(OpenAIModel model)
    {
        var family = ExtractFamily(model.Id);
        return $"{family} model for instruction following and code generation.";
    }
}

/// <summary>
/// Metadata structure for known models.
/// </summary>
internal record ModelMetadata(
    string? DisplayName,
    string? Owner,
    string? Description,
    string? ModelFamily,
    string? Modality,
    int ContextLength,
    int MaxOutputTokens,
    bool SupportsTools,
    bool SupportsVision,
    string[] Tags,
    bool IsFree
)
{
    public static readonly ModelMetadata Default = new(
        null, null, null, null, null, 8192, 4096, true, false, Array.Empty<string>(), false
    );
}

/// <summary>
/// Static dictionary of known model metadata for enrichment.
/// Covers the most popular free models.
/// </summary>
internal static class KnownModels
{
    private static readonly Dictionary<string, ModelMetadata> _models = new()
    {
        ["meta/llama-3.1-405b-instruct"] = new(
            "Llama 3.1 405B Instruct",
            "meta",
            "Large-scale instruction-following model with 128K context",
            "Llama",
            "Text",
            128000,
            4096,
            true,
            false,
            new[] { "llm", "instruction-following", "large-model" },
            false
        ),
        ["meta/llama-3.1-70b-instruct"] = new(
            "Llama 3.1 70B Instruct",
            "meta",
            "High-performance instruction-following model",
            "Llama",
            "Text",
            128000,
            4096,
            true,
            false,
            new[] { "llm", "instruction-following" },
            true
        ),
        ["meta/llama-3.1-8b-instruct"] = new(
            "Llama 3.1 8B Instruct",
            "meta",
            "Efficient instruction-following model",
            "Llama",
            "Text",
            128000,
            4096,
            true,
            false,
            new[] { "llm", "fast", "efficient" },
            true
        ),
        ["deepseek-ai/deepseek-v4-flash"] = new(
            "DeepSeek V4 Flash",
            "deepseek",
            "Fast reasoning model with large context",
            "DeepSeek",
            "Text",
            64000,
            4096,
            true,
            false,
            new[] { "reasoning", "fast", "code" },
            true
        ),
        ["google/gemma-2-2b-it"] = new(
            "Gemma 2 2B Instruct",
            "google",
            "Compact instruction-following model",
            "Gemma",
            "Text",
            8000,
            8192,
            true,
            false,
            new[] { "fast", "efficient", "google" },
            true
        ),
        ["google/gemma-3n-e2b-it"] = new(
            "Gemma 3N 2B Instruct",
            "google",
            "Efficient Gemma variant",
            "Gemma",
            "Text",
            8000,
            8192,
            true,
            false,
            new[] { "fast", "nvidia" },
            true
        ),
        ["bytedance/seed-oss-36b-instruct"] = new(
            "Seed OSS 36B Instruct",
            "bytedance",
            "High-performance open source model",
            "Seed",
            "Text",
            32000,
            4096,
            true,
            false,
            new[] { "fast", "oss" },
            true
        ),
        ["openai/gpt-oss-120b"] = new(
            "GPT OSS 120B",
            "openai",
            "Large-scale open source GPT variant",
            "GPT",
            "Text",
            32000,
            4096,
            true,
            false,
            new[] { "large-model", "oss" },
            true
        ),
        ["nvidia/llama-3.1-nemotron-nano-8b-v1"] = new(
            "Nemotron Nano 8B",
            "nvidia",
            "NVIDIA optimized efficient model",
            "Nemotron",
            "Text",
            32000,
            4096,
            true,
            false,
            new[] { "fast", "nvidia-optimized" },
            true
        ),
        ["mistralai/mistral-7b-instruct-v0.3"] = new(
            "Mistral 7B Instruct v0.3",
            "mistralai",
            "Popular open instruction-following model",
            "Mistral",
            "Text",
            32000,
            4096,
            true,
            false,
            new[] { "oss", "popular", "fast" },
            true
        ),
        ["mistralai/mistral-small-4-119b-2603"] = new(
            "Mistral Small 119B",
            "mistralai",
            "Large Mistral model with strong reasoning",
            "Mistral",
            "Text",
            32000,
            4096,
            true,
            false,
            new[] { "reasoning", "large-model" },
            true
        ),
        ["microsoft/phi-4-mini-instruct"] = new(
            "Phi-4 Mini Instruct",
            "microsoft",
            "Microsoft's efficient small model",
            "Phi",
            "Text",
            16000,
            4096,
            true,
            false,
            new[] { "fast", "efficient", "microsoft" },
            true
        )
    };

    public static ModelMetadata GetOrDefault(string modelId, ModelMetadata defaultValue)
    {
        return _models.TryGetValue(modelId, out var metadata) ? metadata : defaultValue;
    }
}