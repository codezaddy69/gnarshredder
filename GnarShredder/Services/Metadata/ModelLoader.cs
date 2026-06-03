using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Caching;
using OpenAI;
using OpenAI.Models;

namespace GnarShredder.Services.Metadata;

/// <summary>
/// Concrete implementation of IModelLoader.
/// Uses a shared HttpClient (configured via DI) and AppConfig to call the NVIDIA/OpenAI endpoint.
/// Falls back to the built‑in free model list on timeout or error.
/// </summary>
public class ModelLoader : IModelLoader
{
    private readonly HttpClient _httpClient;
    private readonly AppConfig _config;
    private readonly ConsoleLogger _logger;
    private readonly ModelCache _cache;
    private readonly ModelMetadataProvider _provider;

    // 10‑second default timeout – can be overridden via the CancellationToken passed by callers.
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    public ModelLoader(HttpClient httpClient, AppConfig config, ConsoleLogger logger, ModelCache cache)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _httpClient.Timeout = DefaultTimeout;
        // Re‑use the same HttpClient for the metadata provider.
        _provider = new ModelMetadataProvider(_httpClient);
    }

    public async Task<IReadOnlyList<string>> LoadHeaderModelsAsync(bool forceFree, CancellationToken cancellationToken = default)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCts.CancelAfter(DefaultTimeout);
        var token = linkedCts.Token;

        try
        {
            // If we have a valid cache and are not forced to free‑only, use it.
            if (_cache.IsCacheValid && !forceFree)
            {
                var cached = _cache.GetModelsSync();
                return cached.Select(m => m.Id)
                    .Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30)
                    .ToList();
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[ModelLoader] Header cache inspection failed: {ex.Message}");
        }

        // Force free models or missing API key ⇒ return the built‑in list.
        if (forceFree || string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
        {
            return AppConfig.KnownFreeModelIds
                .Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30)
                .ToList();
        }

        try
        {
            var apiModels = await FetchFromApiAsync(token);
            var ids = apiModels.Select(m => m.Id)
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30)
                .ToList();
            // Populate the cache for later detailed loads.
            // enriched list not needed for header loading
            return ids;
        }
        catch (TaskCanceledException)
        {
            _logger?.LogInfo("[ModelLoader] Header model load timed out – falling back to free models.");
            return AppConfig.KnownFreeModelIds
                .Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[ModelLoader] Header model load failed: {ex.Message}");
            return AppConfig.KnownFreeModelIds
                .Take(_config.ModelListCount > 0 ? _config.ModelListCount : 30)
                .ToList();
        }
    }

    public async Task<IReadOnlyList<ModelInfo>> LoadDetailModelsAsync(bool forceFree, CancellationToken cancellationToken = default)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCts.CancelAfter(DefaultTimeout);
        var token = linkedCts.Token;

        // Cache hit (unless forced free).
        if (_cache.IsCacheValid && !forceFree)
        {
            return _cache.GetModelsSync();
        }

        // Free‑only path – use provider's built‑in list.
        if (forceFree || string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
        {
            return _provider.GetKnownFreeModels();
        }

        try
        {
            var apiModels = await FetchFromApiAsync(token);
            var enriched = apiModels.Select(m => _provider.EnrichModel(m)).ToList();
            return enriched;
        }
        catch (TaskCanceledException)
        {
            _logger?.LogInfo("[ModelLoader] Detail model load timed out – falling back to free models.");
            return _provider.GetKnownFreeModels();
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[ModelLoader] Detail model load failed: {ex.Message}");
            return _provider.GetKnownFreeModels();
        }
    }

    // Helper that calls the OpenAI endpoint directly.
    private async Task<IReadOnlyList<OpenAIModel>> FetchFromApiAsync(CancellationToken ct)
    {
        try
        {
            var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(_config.NvidiaBaseUrl) };
            var client = new OpenAIClient(new System.ClientModel.ApiKeyCredential(_config.NvidiaApiKey), clientOptions);
            var response = await client.GetOpenAIModelClient().GetModelsAsync(ct);
            return response.Value;
        }
        catch (TaskCanceledException)
        {
            throw; // propagate cancellation.
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[ModelLoader] API fetch error: {ex.Message}");
            return Array.Empty<OpenAIModel>();
        }
    }
}
