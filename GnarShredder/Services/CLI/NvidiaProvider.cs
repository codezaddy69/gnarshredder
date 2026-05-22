using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using Microsoft.Extensions.Options;
using System.ComponentModel;

using OpenAI;
using OpenAI.Chat;
using CoreChatMessage = GnarShredder.Models.Core.ChatMessage;

namespace GnarShredder.Services.CLI;

public class NvidiaProvider : ICliProvider
{
    private OpenAIClient? _client;
    private OpenAI.Chat.ChatClient? _chatClient;
    private readonly ConsoleLogger _logger;
    private readonly AppConfig _config;

public NvidiaProvider(IOptions<NvidiaSettings> settings, ConsoleLogger logger, AppConfig config)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        // Subscribe to config changes to recreate client when API key or BaseUrl changes
        _config.PropertyChanged += Config_PropertyChanged;
        InitializeClient(settings.Value.ApiKey, settings.Value.BaseUrl, settings.Value.Model);
    }

    private void Config_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(_config.NvidiaApiKey) || e.PropertyName == nameof(_config.NvidiaBaseUrl) || e.PropertyName == nameof(_config.NvidiaModel))
        {
            // Reinitialize client with new settings
            InitializeClient(_config.NvidiaApiKey, _config.NvidiaBaseUrl, _config.NvidiaModel);
        }
    }

    private void InitializeClient(string apiKey, string baseUrl, string model)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger?.LogError("[ERROR] NVIDIA API key is missing. Provider will not be usable.", GnarShredder.Models.Console.LogSource.AI);
            _client = null;
            _chatClient = null;
            return;
        }
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(baseUrl) };
        _client = new OpenAIClient(new System.ClientModel.ApiKeyCredential(apiKey), clientOptions);
        _chatClient = _client.GetChatClient(model);
    }

    public async Task<CoreChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent = null,
        CancellationToken cancellationToken = default)
    {
        var messages = new List<OpenAI.Chat.ChatMessage>
        {
            new UserChatMessage(prompt)
        };

        var requestOptions = new ChatCompletionOptions
        {
            Temperature = (float)_config.Temperature
        };

        var sb = new StringBuilder();
        string? sessionId = null;

        _logger?.LogInfo($"[API] Starting request to {_config.NvidiaBaseUrl} with model {_config.NvidiaModel}", GnarShredder.Models.Console.LogSource.AI);

        try
        {
            if (_chatClient == null)
                {
                    var errMsg = "OpenAI client not initialized due to missing API key.";
                    _logger?.LogError(errMsg, GnarShredder.Models.Console.LogSource.AI);
                    throw new InvalidOperationException(errMsg);
                }
                await foreach (var update in _chatClient.CompleteChatStreamingAsync(messages, requestOptions, cancellationToken))
            {
                var part = update.ContentUpdate?.FirstOrDefault();
                if (part != null)
                {
                    var txt = part.Text;
                    sb.Append(txt);
                    onStreamEvent?.Invoke(txt);
                }


            }
                _logger?.LogInfo($"[API] Response received ({sb.Length} characters)", GnarShredder.Models.Console.LogSource.AI);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"OpenAI error: {ex.Message}", GnarShredder.Models.Console.LogSource.AI, ex.StackTrace);
            throw new InvalidOperationException($"OpenAI request failed: {ex.Message}", ex);
        }
        finally
        {
            _logger?.LogInfo($"[API] Request completed", GnarShredder.Models.Console.LogSource.AI);
        }

        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            _config.SessionId = sessionId;
        }

        // Return the app's own ChatMessage type
        return new GnarShredder.Models.Core.ChatMessage
        {
            Role = "assistant",
            Content = sb.ToString(),
            SessionId = sessionId
        };
    }
}
