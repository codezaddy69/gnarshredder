using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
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

    public NvidiaProvider(ConsoleLogger logger, AppConfig config)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));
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

            _logger?.LogInfo($"[API] Response received ({sb.Length} characters)", LogSource.AI);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            _logger?.LogError($"OpenAI error: {ex.Message}", LogSource.AI, ex.StackTrace);
            throw new InvalidOperationException($"OpenAI request failed: {ex.Message}", ex);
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
                }
            }
        }

        messages.Add(new UserChatMessage(prompt));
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
            options.Tools.Add(ChatTool.CreateFunctionTool(
                functionName: "read_file",
                functionDescription: "Read a file from disk and return its contents. Use this when you need to examine code, configuration files, or any text file the user asks about.",
                functionParameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        path = new
                        {
                            type = "string",
                            description = "Path to the file. Use a relative path from the project directory or an absolute path."
                        }
                    },
                    required = new[] { "path" }
                })
            ));

            options.Tools.Add(ChatTool.CreateFunctionTool(
                functionName: "list_directory",
                functionDescription: "List files and folders in a directory. Returns name, type (file/dir), size in bytes, and last modified date for each entry. Use this when the user asks what's in a folder or wants to browse the project structure.",
                functionParameters: BinaryData.FromObjectAsJson(new
                {
                    type = "object",
                    properties = new
                    {
                        path = new
                        {
                            type = "string",
                            description = "Path to the directory. Use a relative path from the project directory or an absolute path."
                        }
                    },
                    required = new[] { "path" }
                })
            ));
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

            // If the finish reason is ToolCalls, break out after this update is fully processed
            if (update.FinishReason == ChatFinishReason.ToolCalls)
            {
                break;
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
        CancellationToken ct)
    {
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

        // Execute each tool call
        foreach (var tc in toolCalls.Values)
        {
            var path = ExtractPathFromArgs(tc.ArgumentsBuilder.ToString());
            string result;

            if (string.IsNullOrEmpty(path))
            {
                result = $"Error: No path provided to {tc.Name} tool.";
            }
            else switch (tc.Name)
            {
                case "list_directory":
                    result = ListDirectoryWithSecurity(path, workingDirectory);
                    break;
                case "read_file":
                default:
                    result = ReadFileWithSecurity(path, workingDirectory);
                    break;
            }

            messages.Add(new ToolChatMessage(tc.ToolCallId, result));
        }

        // Make second streaming request with tool results
        sb.Clear();
        _logger?.LogInfo($"[API] Sending follow-up request with tool results", LogSource.AI);

        if (_chatClient == null)
        {
            _logger?.LogError("[API] ChatClient not initialized", LogSource.AI);
            return;
        }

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

            // Handle nested tool calls (rare but possible)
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
                    await HandleToolCallsAsync(messages, options, sb, nestedCalls, workingDirectory, onStreamEvent, ct);
                }
                break;
            }
        }
    }

    private static string? ExtractPathFromArgs(string argsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(argsJson);
            return doc.RootElement.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private string ReadFileWithSecurity(string path, string? workingDirectory)
    {
        try
        {
            string resolvedPath;

            if (Path.IsPathRooted(path))
            {
                resolvedPath = Path.GetFullPath(path);
            }
            else if (!string.IsNullOrEmpty(workingDirectory))
            {
                resolvedPath = Path.GetFullPath(Path.Combine(workingDirectory, path));
            }
            else
            {
                resolvedPath = Path.GetFullPath(path);
            }

            // Security check: prevent directory traversal outside project directory
            if (!_config.AllowOutsideProjectRead && !string.IsNullOrEmpty(_config.ProjectDirectory))
            {
                var projectDir = Path.GetFullPath(_config.ProjectDirectory);
                if (!resolvedPath.StartsWith(projectDir, StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogWarning($"[SECURITY] Blocked read of file outside project directory: {resolvedPath}", LogSource.AI);
                    return $"Error: Access denied. File '{path}' is outside the project directory and reading outside the project is disabled.";
                }
            }

            // Check for path traversal patterns
            if (resolvedPath.Contains(".." + Path.DirectorySeparatorChar) || resolvedPath.Contains(".." + Path.AltDirectorySeparatorChar))
            {
                return "Error: Path traversal detected ('..'). Access denied.";
            }

            if (!File.Exists(resolvedPath))
            {
                return $"Error: File not found: {resolvedPath}";
            }

            // External script override
            if (!string.IsNullOrWhiteSpace(_config.ReadToolScriptPath))
            {
                return ReadFileViaExternalScript(_config.ReadToolScriptPath, resolvedPath);
            }

            var content = File.ReadAllText(resolvedPath);
            _logger?.LogInfo($"[API] Read file: {resolvedPath} ({content.Length} chars)", LogSource.AI);
            return content;
        }
        catch (UnauthorizedAccessException)
        {
            return $"Error: Access denied to file: {path}";
        }
        catch (IOException ex)
        {
            return $"Error reading file: {ex.Message}";
        }
    }

    private string ListDirectoryWithSecurity(string path, string? workingDirectory)
    {
        try
        {
            string resolvedPath;

            if (Path.IsPathRooted(path))
            {
                resolvedPath = Path.GetFullPath(path);
            }
            else if (!string.IsNullOrEmpty(workingDirectory))
            {
                resolvedPath = Path.GetFullPath(Path.Combine(workingDirectory, path));
            }
            else
            {
                resolvedPath = Path.GetFullPath(path);
            }

            // Security check: prevent directory traversal outside project directory
            if (!_config.AllowOutsideProjectRead && !string.IsNullOrEmpty(_config.ProjectDirectory))
            {
                var projectDir = Path.GetFullPath(_config.ProjectDirectory);
                if (!resolvedPath.StartsWith(projectDir, StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogWarning($"[SECURITY] Blocked directory listing outside project directory: {resolvedPath}", LogSource.AI);
                    return $"Error: Access denied. Path '{path}' is outside the project directory.";
                }
            }

            // Check for path traversal patterns
            if (resolvedPath.Contains(".." + Path.DirectorySeparatorChar) || resolvedPath.Contains(".." + Path.AltDirectorySeparatorChar))
            {
                return "Error: Path traversal detected ('..'). Access denied.";
            }

            if (!Directory.Exists(resolvedPath))
            {
                return $"Error: Directory not found: {resolvedPath}";
            }

            var entries = new List<object>();

            foreach (var dir in Directory.GetDirectories(resolvedPath))
            {
                var dirInfo = new DirectoryInfo(dir);
                entries.Add(new
                {
                    name = dirInfo.Name,
                    type = "directory",
                    size = (long)0,
                    lastModified = dirInfo.LastWriteTimeUtc.ToString("O")
                });
            }

            foreach (var file in Directory.GetFiles(resolvedPath))
            {
                var fileInfo = new FileInfo(file);
                entries.Add(new
                {
                    name = fileInfo.Name,
                    type = "file",
                    size = fileInfo.Length,
                    lastModified = fileInfo.LastWriteTimeUtc.ToString("O")
                });
            }

            var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            _logger?.LogInfo($"[API] Listed directory: {resolvedPath} ({entries.Count} entries)", LogSource.AI);
            return json;
        }
        catch (UnauthorizedAccessException)
        {
            return $"Error: Access denied to directory: {path}";
        }
        catch (IOException ex)
        {
            return $"Error listing directory: {ex.Message}";
        }
    }

    private static string ReadFileViaExternalScript(string scriptPath, string filePath)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = scriptPath,
                    Arguments = $"\"{filePath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit(10000);

            if (!string.IsNullOrEmpty(error))
            {
                return $"Error from external script: {error}";
            }
            return output;
        }
        catch (Exception ex)
        {
            return $"Error executing external script '{scriptPath}': {ex.Message}";
        }
    }

    public void Dispose()
    {
        _config.PropertyChanged -= Config_PropertyChanged;
    }

    private class PendingToolCall
    {
        public string ToolCallId { get; set; } = "";
        public string Name { get; set; } = "";
        public StringBuilder ArgumentsBuilder { get; set; } = new();
    }
}
