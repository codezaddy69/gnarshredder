using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Tools;
using System.ComponentModel;

using OpenAI;
using OpenAI.Chat;
using OpenAI.Models;
using CoreChatMessage = GnarShredder.Models.Core.ChatMessage;

namespace GnarShredder.Services.CLI;

public class NvidiaProvider : ICliProvider, IDisposable
{
    private OpenAIClient? _client;
    private OpenAI.Chat.ChatClient? _chatClient;
    private readonly ConsoleLogger _logger;
    private readonly AppConfig _config;
    private readonly ToolRegistry _toolRegistry;

    public NvidiaProvider(ConsoleLogger logger, AppConfig config, ToolRegistry toolRegistry)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _config.PropertyChanged += Config_PropertyChanged;
        InitializeClient(_config.NvidiaApiKey, _config.NvidiaBaseUrl, _config.NvidiaModel);
    }

    private void Config_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(_config.NvidiaApiKey) || e.PropertyName == nameof(_config.NvidiaBaseUrl) || e.PropertyName == nameof(_config.NvidiaModel))
        {
            InitializeClient(_config.NvidiaApiKey, _config.NvidiaBaseUrl, _config.NvidiaModel);
        }
    }

    private void InitializeClient(string apiKey, string baseUrl, string model)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger?.LogError("[ERROR] NVIDIA API key is missing. Provider will not be usable.", LogSource.AI);
            _client = null;
            _chatClient = null;
            return;
        }
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            _logger?.LogError("[ERROR] NVIDIA Base URL is empty. Using default.", LogSource.AI);
            baseUrl = "https://integrate.api.nvidia.com/v1";
        }
        if (string.IsNullOrWhiteSpace(model))
        {
            _logger?.LogWarning("[WARN] NVIDIA model is empty. Using default.", LogSource.AI);
            model = "openai/gpt-oss-120b";
        }
        try
        {
            var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(baseUrl) };
            _client = new OpenAIClient(new System.ClientModel.ApiKeyCredential(apiKey), clientOptions);
            _chatClient = _client.GetChatClient(model);
        }
        catch (UriFormatException ex)
        {
            _logger?.LogError($"Invalid Base URL format: {ex.Message}", LogSource.AI, ex.StackTrace);
            _client = null;
            _chatClient = null;
        }
    }

    public async Task WarmupAsync(CancellationToken cancellationToken = default)
    {
        if (_client == null) return;
        try
        {
            _logger?.LogInfo("[WARMUP] Warming HTTP pipeline...", LogSource.AI);
            var modelClient = _client.GetOpenAIModelClient();
            await modelClient.GetModelsAsync(cancellationToken);
            _logger?.LogInfo("[WARMUP] HTTP pipeline warmed successfully", LogSource.AI);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning($"[WARMUP] HTTP warmup failed (non-fatal): {ex.Message}", LogSource.AI);
        }
    }

    public async Task<CoreChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent = null,
        CancellationToken cancellationToken = default,
        IReadOnlyList<CoreChatMessage>? history = null,
        string? systemPrompt = null)
    {
        if (_chatClient == null)
        {
            var errMsg = "OpenAI client not initialized due to missing API key.";
            _logger?.LogError(errMsg, LogSource.AI);
            throw new InvalidOperationException(errMsg);
        }

        var messages = BuildMessageList(prompt, history, systemPrompt);
        var requestOptions = CreateRequestOptions();
        var sb = new StringBuilder();

        _logger?.LogInfo($"[API] Starting request to {_config.NvidiaBaseUrl} with model {_config.NvidiaModel}", LogSource.AI);

        try
        {
            var toolCalls = await StreamAndCollectToolCallsAsync(
                messages, requestOptions, sb, onStreamEvent, cancellationToken);

            if (toolCalls.Count > 0)
            {
                _logger?.LogInfo($"[API] Tool calls detected ({toolCalls.Count}), executing and making follow-up request", LogSource.AI);
                await HandleToolCallsAsync(messages, requestOptions, sb, toolCalls, workingDirectory, onStreamEvent, cancellationToken);
            }
            else if (sb.Length > 0)
            {
                // Model may have written text-based JSON tool calls instead of using native API function calling
                var textCalls = ExtractToolCallsFromText(sb.ToString());
                if (textCalls.Count > 0)
                {
                    _logger?.LogInfo($"[API] Detected {textCalls.Count} text-based tool calls in initial response", LogSource.AI);
                    sb.Clear();
                    var pendingCalls = new Dictionary<int, PendingToolCall>();
                    foreach (var tc in textCalls)
                        pendingCalls[pendingCalls.Count] = tc;
                    await HandleToolCallsAsync(messages, requestOptions, sb, pendingCalls, workingDirectory, onStreamEvent, cancellationToken);
                }
            }

            _logger?.LogInfo($"[API] Response received ({sb.Length} characters)", LogSource.AI);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var userMsg = NormalizeApiError(ex, _config.NvidiaModel);
            _logger?.LogWarning($"[API] {userMsg}", LogSource.AI);
            throw new InvalidOperationException(userMsg, ex);
        }
        finally
        {
            _logger?.LogInfo($"[API] Request completed", LogSource.AI);
        }

        return new CoreChatMessage
        {
            Role = "assistant",
            Content = sb.ToString()
        };
    }

    private List<OpenAI.Chat.ChatMessage> BuildMessageList(
        string prompt,
        IReadOnlyList<CoreChatMessage>? history,
        string? systemPrompt)
    {
        var messages = new List<OpenAI.Chat.ChatMessage>();

        if (!string.IsNullOrWhiteSpace(systemPrompt))
        {
            messages.Add(new SystemChatMessage(systemPrompt));
        }

        if (history != null)
        {
            foreach (var msg in history)
            {
                if (string.IsNullOrWhiteSpace(msg.Content) && !msg.IsToolCall)
                    continue;

                switch (msg.Role)
                {
                    case "User":
                        messages.Add(new UserChatMessage(msg.Content));
                        break;
                    case "Assistant" when msg.IsToolCall:
                        var toolCalls = new List<ChatToolCall>();
                        if (!string.IsNullOrEmpty(msg.ToolCallId))
                        {
                            toolCalls.Add(ChatToolCall.CreateFunctionToolCall(
                                msg.ToolCallId,
                                msg.ToolName ?? "read_file",
                                BinaryData.FromString(msg.ToolArguments ?? "{}")));
                        }
                        messages.Add(new AssistantChatMessage(toolCalls));
                        break;
                    case "Assistant":
                        messages.Add(new AssistantChatMessage(msg.Content));
                        break;
                    case "Tool":
                        if (!string.IsNullOrWhiteSpace(msg.ToolResult))
                            messages.Add(new ToolChatMessage(msg.ToolCallId!, msg.ToolResult!));
                        break;
                }
            }
        }

        // prompt already in history as last user message
        return messages;
    }

    private ChatCompletionOptions CreateRequestOptions()
    {
        var options = new ChatCompletionOptions
        {
            Temperature = (float)Math.Clamp(_config.Temperature, 0.0, 2.0)
        };

        if (_config.ToolsEnabled)
        {
            var tools = _toolRegistry.GetOpenAITools(_config);
            foreach (var tool in tools)
            {
                options.Tools.Add(tool);
            }
            _logger?.LogInfo($"[TOOL] {tools.Count} tools registered from registry.", LogSource.AI);
            options.ToolChoice = ChatToolChoice.CreateAutoChoice();
        }

        return options;
    }

    private async Task<Dictionary<int, PendingToolCall>> StreamAndCollectToolCallsAsync(
        List<OpenAI.Chat.ChatMessage> messages,
        ChatCompletionOptions options,
        StringBuilder sb,
        Action<string>? onStreamEvent,
        CancellationToken ct)
    {
        var pendingToolCalls = new Dictionary<int, PendingToolCall>();

        if (_chatClient == null)
        {
            _logger?.LogError("[API] ChatClient not initialized", LogSource.AI);
            return pendingToolCalls;
        }

        try
        {
            await foreach (var update in _chatClient.CompleteChatStreamingAsync(messages, options, ct))
            {
                if (update.ContentUpdate != null)
                {
                    for (int i = 0; i < update.ContentUpdate.Count; i++)
                    {
                        var part = update.ContentUpdate[i];
                        if (!string.IsNullOrEmpty(part?.Text))
                        {
                            sb.Append(part.Text);
                            onStreamEvent?.Invoke(part.Text);
                        }
                    }
                }

                if (update.ToolCallUpdates != null)
                {
                    foreach (var toolUpdate in update.ToolCallUpdates)
                    {
                        var index = toolUpdate.Index;
                        if (!pendingToolCalls.ContainsKey(index))
                        {
                            pendingToolCalls[index] = new PendingToolCall
                            {
                                ToolCallId = toolUpdate.ToolCallId ?? Guid.NewGuid().ToString(),
                                Name = toolUpdate.FunctionName ?? "read_file",
                                ArgumentsBuilder = new StringBuilder()
                            };
                        }
                        if (toolUpdate.FunctionArgumentsUpdate != null)
                        {
                            pendingToolCalls[index].ArgumentsBuilder.Append(toolUpdate.FunctionArgumentsUpdate.ToString());
                        }
                    }
                }

                if (update.FinishReason == ChatFinishReason.ToolCalls)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning($"[API] Streaming error: {NormalizeApiError(ex, _config.NvidiaModel)}", LogSource.AI);
            throw;
        }

        if (pendingToolCalls.Count > 0 && onStreamEvent != null)
        {
            foreach (var tc in pendingToolCalls.Values)
            {
                onStreamEvent($"EVENT:tool_use|{tc.Name}|{tc.ArgumentsBuilder}|{tc.ToolCallId}");
            }
        }

        return pendingToolCalls;
    }

    private async Task HandleToolCallsAsync(
        List<OpenAI.Chat.ChatMessage> messages,
        ChatCompletionOptions options,
        StringBuilder sb,
        Dictionary<int, PendingToolCall> toolCalls,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken ct,
        int depth = 0)
    {
        int maxDepth = Math.Clamp(_config.MaxToolRecursionDepth, 1, 100); // defensive, from config
        if (depth > maxDepth)
        {
            var errMsg = $"Max tool call recursion depth ({maxDepth}) exceeded.";
            _logger?.LogError($"[TOOL] {errMsg}", LogSource.AI);
            throw new InvalidOperationException(errMsg);
        }

        // Build assistant message with tool calls
        var chatToolCalls = new List<ChatToolCall>();
        foreach (var tc in toolCalls.Values)
        {
            chatToolCalls.Add(ChatToolCall.CreateFunctionToolCall(
                tc.ToolCallId,
                tc.Name,
                BinaryData.FromString(tc.ArgumentsBuilder.ToString())));
        }
        messages.Add(new AssistantChatMessage(chatToolCalls));

        // Execute each tool call via ToolRegistry
        foreach (var tc in toolCalls.Values)
        {
            string result;
            var tool = _toolRegistry.GetTool(tc.Name);

            if (tool != null)
            {
                try
                {
                    using var doc = JsonDocument.Parse(tc.ArgumentsBuilder.ToString());
                    var sid = Guid.TryParse(_config.SessionId, out var parsed) ? parsed : Guid.NewGuid();
                    var toolContext = new ToolContext(
                        SessionId: sid,
                        WorkingDirectory: workingDirectory ?? string.Empty,
                        Config: _config,
                        CancellationToken: ct,
                        OnStreamEvent: null
                    );
                    var toolResult = await tool.ExecuteAsync(doc.RootElement, toolContext, ct);
                    result = toolResult.Content;
                }
                catch (JsonException ex)
                {
                    result = $"Error: Invalid arguments for tool '{tc.Name}': {ex.Message}";
                    _logger?.LogError($"[TOOL] Argument parse error for '{tc.Name}': {ex.Message}", LogSource.AI);
                }
                catch (Exception ex)
                {
                    result = $"Error executing tool '{tc.Name}': {ex.Message}";
                    _logger?.LogError($"[TOOL] Execution error for '{tc.Name}': {ex.Message}", LogSource.AI);
                }
            }
            else
            {
                var available = string.Join(", ", _toolRegistry.GetAllTools().Select(t => t.Name));
                result = $"Error: Unknown tool '{tc.Name}'. Available tools: {available}";
                _logger?.LogWarning($"[TOOL] Unknown tool requested: '{tc.Name}'", LogSource.AI);
            }

            messages.Add(new ToolChatMessage(tc.ToolCallId, result));
            onStreamEvent?.Invoke($"EVENT:tool_result|{tc.Name}|{tc.ToolCallId}|{result}");
        }

        // Make second streaming request with tool results
        sb.Clear();
        _logger?.LogInfo($"[API] Sending follow-up request with tool results", LogSource.AI);

        if (_chatClient == null)
        {
            _logger?.LogError("[API] ChatClient not initialized", LogSource.AI);
            return;
        }

        try
        {
            await foreach (var update in _chatClient.CompleteChatStreamingAsync(messages, options, ct))
            {
                if (update.ContentUpdate != null)
                {
                    for (int i = 0; i < update.ContentUpdate.Count; i++)
                    {
                        var part = update.ContentUpdate[i];
                        if (!string.IsNullOrEmpty(part?.Text))
                        {
                            sb.Append(part.Text);
                            onStreamEvent?.Invoke(part.Text);
                        }
                    }
                }

                if (update.FinishReason == ChatFinishReason.ToolCalls)
                {
                    _logger?.LogInfo("[API] Nested tool calls detected, recursing", LogSource.AI);
                    var nestedCalls = new Dictionary<int, PendingToolCall>();
                    foreach (var toolUpdate in update.ToolCallUpdates ?? Enumerable.Empty<StreamingChatToolCallUpdate>())
                    {
                        var idx = toolUpdate.Index;
                        nestedCalls[idx] = new PendingToolCall
                        {
                            ToolCallId = toolUpdate.ToolCallId ?? Guid.NewGuid().ToString(),
                            Name = toolUpdate.FunctionName ?? "read_file",
                            ArgumentsBuilder = new StringBuilder(toolUpdate.FunctionArgumentsUpdate?.ToString() ?? "")
                        };
                    }
                    if (nestedCalls.Count > 0)
                    {
                        await HandleToolCallsAsync(messages, options, sb, nestedCalls, workingDirectory, onStreamEvent, ct, depth + 1);
                    }
                    break;
                }
            }

            // After streaming ends, check if response contained text-based tool calls (defensive processing)
            if (sb.Length > 0)
            {
                var fullText = sb.ToString();
                var textCalls = ExtractToolCallsFromText(fullText);
                if (textCalls.Count > 0)
                {
                    _logger?.LogInfo($"[TOOL] Detected {textCalls.Count} text-based tool invocations in follow-up response", LogSource.AI);
                    // Clear the text buffer so JSON tool invocations don't appear as assistant text
                    sb.Clear();
                    
                    // Add text-based calls to pending calls for recursive processing
                    var pendingCalls = new Dictionary<int, PendingToolCall>();
                    foreach (var tc in textCalls)
                    {
                        pendingCalls[pendingCalls.Count] = tc;
                    }
                    
                    // Recurse to handle these text-based calls (defensive: ensure we don't exceed max depth)
                    if (pendingCalls.Count > 0 && depth + 1 <= maxDepth)
                    {
                        await HandleToolCallsAsync(messages, options, sb, pendingCalls, workingDirectory, onStreamEvent, ct, depth + 1);
                    }
                    else if (pendingCalls.Count > 0)
                    {
                        _logger?.LogWarning($"[TOOL] Skipping text-based tool calls due to max depth limit", LogSource.AI);
                    }
                }
            }

            // If still no content and tools were executed, provide a meaningful summary for the user
            if (sb.Length == 0 && toolCalls.Count > 0)
            {
                var toolNames = string.Join(", ", toolCalls.Values.Select(tc => tc.Name));
                _logger?.LogInfo($"[TOOL] No text response after executing tools: {toolNames}", LogSource.AI);
                sb.Append($"✅ Executed {toolCalls.Count} tools: {toolNames}");
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning($"[API] Follow-up streaming error: {NormalizeApiError(ex, _config.NvidiaModel)}", LogSource.AI);
            throw;
        }
    }

    public void Dispose()
    {
        _config.PropertyChanged -= Config_PropertyChanged;
    }

    private static string NormalizeApiError(Exception ex, string modelId)
    {
        var msg = ex.Message;
        if (msg.Contains("404"))
            return $"Model '{modelId}' not found at endpoint. Check the model name and your API URL.";
        if (msg.Contains("401") || msg.Contains("Unauthorized"))
            return "API request unauthorized. Check your API key.";
        if (msg.Contains("429") || msg.Contains("Rate limit"))
            return "Rate limited. Wait a moment and try again.";
        if (msg.Contains("400") || msg.Contains("Bad Request"))
            return $"Request rejected for model '{modelId}'. The model may not support this endpoint.";
        if (msg.Contains("timeout", StringComparison.OrdinalIgnoreCase) || msg.Contains("timed out", StringComparison.OrdinalIgnoreCase))
            return "Request timed out. The model may be overloaded or unavailable.";
        return $"Request failed: {msg}";
    }

    /// <summary>
    /// Extracts tool calls from text content using JSON pattern matching.
    /// Scans text for JSON objects with "tool" and "arguments" properties.
    /// Used to handle models that write tool invocations as plain text.
    /// </summary>
    /// <param name="text">Text content to scan for JSON tool invocations</param>
    /// <returns>List of PendingToolCall objects found in text</returns>
    private static List<PendingToolCall> ExtractToolCallsFromText(string text)
    {
        var results = new List<PendingToolCall>();
        if (string.IsNullOrWhiteSpace(text)) return results;

        int idx = 0;
        while (idx < text.Length)
        {
            // Look for start of JSON tool invocation (case-insensitive)
            var start = text.IndexOf("{\"tool\":", idx, StringComparison.OrdinalIgnoreCase);
            if (start < 0) break;

            // Find the matching closing brace (defensive brace counting)
            int braceDepth = 0;
            int end = -1;
            for (int i = start; i < text.Length; i++)
            {
                if (text[i] == '{') braceDepth++;
                else if (text[i] == '}')
                {
                    braceDepth--;
                    if (braceDepth == 0) 
                    { 
                        end = i; 
                        break; 
                    }
                }
            }
            if (end < 0) break; // Incomplete JSON, stop scanning

            var json = text.Substring(start, end - start + 1);
            idx = end + 1;

            try
            {
                // Parse JSON and validate structure
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                
                // Validate required properties and types
                if (!root.TryGetProperty("tool", out var toolProp) || toolProp.ValueKind != JsonValueKind.String)
                    continue;
                if (!root.TryGetProperty("arguments", out var argsProp) || argsProp.ValueKind != JsonValueKind.Object)
                    continue;

                // Extract tool information
                var toolName = toolProp.GetString()!;
                var argsJson = argsProp.GetRawText();
                var callId = Guid.NewGuid().ToString();

                results.Add(new PendingToolCall
                {
                    ToolCallId = callId,
                    Name = toolName,
                    ArgumentsBuilder = new StringBuilder(argsJson)
                });
            }
            catch (JsonException)
            {
                // Malformed JSON, skip and continue scanning (defensive: don't fail entire operation)
            }
        }

        return results;
    }

    private class PendingToolCall
    {
        public string ToolCallId { get; set; } = "";
        public string Name { get; set; } = "";
        public StringBuilder ArgumentsBuilder { get; set; } = new();
    }
}
