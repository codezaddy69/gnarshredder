using System.Diagnostics;
using System.Text;
using System.Text.Json;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Models.Console;

namespace GnarShredder.Services.CLI;

public class GeminiCliProvider : ICliProvider
{
    private readonly string _cliPath;
    private readonly string _model;
    private readonly string _outputFormat;
    private readonly ConsoleLogger _logger;
    private readonly AppConfig _config;

    public GeminiCliProvider(string cliPath, string model, string outputFormat, ConsoleLogger logger, AppConfig config)
    {
        _cliPath = cliPath ?? "gemini";
        _model = model ?? "gemini-2.5-flash";
        _outputFormat = outputFormat ?? "stream-json";
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public async Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken,
        ConsoleLogger logger)
    {
        Console.WriteLine($"[DEBUG] GeminiCliProvider.ExecuteAsync started");

        // Retry logic for transient failures
        const int maxRetries = 3;
        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                var arguments = $"\"{EscapeArg(prompt)}\" --model {_model} --output-format {_outputFormat}";
                _logger.LogInfo($"Executing Gemini CLI (attempt {attempt}/{maxRetries}): {_cliPath} {arguments}", LogSource.AI);

                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = _cliPath,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };

                if (!string.IsNullOrEmpty(workingDirectory))
                {
                    process.StartInfo.WorkingDirectory = workingDirectory;
                    AppConfig.Log($"Working directory: {workingDirectory}");
                }

                var responseBuilder = new StringBuilder();
                var hasError = false;
                string currentSessionId = string.Empty;
                var stderrMessages = new StringBuilder();

                process.OutputDataReceived += (sender, args) =>
                {
                    if (string.IsNullOrEmpty(args.Data))
                    {
                        return;
                    }

                    AppConfig.Log($"[Gemini] stdout: {args.Data}");

                    try
                    {
                        var jsonEvent = JsonSerializer.Deserialize<JsonElement>(args.Data);

                        if (jsonEvent.TryGetProperty("type", out var typeProperty))
                        {
                            var eventTypeStr = typeProperty.GetString();
                            if (eventTypeStr == "tool_use")
                            {
                                _logger.LogInfo($"Raw tool event JSON: {args.Data}", LogSource.AI);
                            }
                    var eventType = typeProperty.GetString();
                    AppConfig.Log($"[Gemini] JSON event type: {eventType}");

                    string eventData = string.Empty;

                    switch (eventType)
                    {
                        case "init":
                            var sessionId = jsonEvent.TryGetProperty("session_id", out var sid) ? sid.GetString() ?? "unknown" : "unknown";
                            var model = jsonEvent.TryGetProperty("model", out var mdl) ? mdl.GetString() ?? "unknown" : "unknown";
                            currentSessionId = sessionId; // Store for status bar
                            eventData = $"{sessionId}|{model}";
                            break;

                        case "message":
                            var role = jsonEvent.TryGetProperty("role", out var roleProperty) ? roleProperty.GetString() ?? "unknown" : "unknown";
                            var contentText = jsonEvent.TryGetProperty("content", out var content) ? content.GetString() ?? string.Empty : string.Empty;
                            eventData = $"{role}|{contentText}";
                            // Keep streaming for assistant messages
                            if (role == "assistant" && !string.IsNullOrEmpty(contentText))
                            {
                                responseBuilder.Append(contentText);
                                onStreamEvent?.Invoke(contentText);
                            }
                            break;

                        case "tool_use":
                            var toolData = ParseToolCall(jsonEvent);
                            eventData = $"{toolData.name}|{toolData.args}|{toolData.id}";
                            _logger.LogInfo($"Tool call: {toolData.name}", LogSource.AI);
                            break;

                        case "tool_result":
                            var toolId = jsonEvent.TryGetProperty("tool_id", out var tid) ? tid.GetString() ?? "unknown" : "unknown";
                            var status = jsonEvent.TryGetProperty("status", out var stat) ? stat.GetString() ?? "unknown" : "unknown";
                            var output = jsonEvent.TryGetProperty("output", out var outp) ? outp.GetString() ?? string.Empty : string.Empty;
                            eventData = $"{toolId}|{status}|{output}";
                            break;

                        case "error":
                            var errorText = jsonEvent.TryGetProperty("message", out var errorMessage) ? errorMessage.GetString() ?? "Unknown error" : "Unknown error";
                            eventData = errorText;
                            hasError = true;
                            responseBuilder.AppendLine($"Error: {errorText}");
                            break;

                        case "result":
                            var resultStatus = jsonEvent.TryGetProperty("status", out var rstat) ? rstat.GetString() ?? "unknown" : "unknown";
                            var stats = jsonEvent.TryGetProperty("stats", out var rstats) ? rstats.GetRawText() : "{}";
                            eventData = $"{resultStatus}|{stats}";
                            break;

                        default:
                            eventData = jsonEvent.GetRawText();
                            AppConfig.Log($"Unknown event type: {eventType}");
                            break;
                    }

                    // Send EVENT for all types
                    onStreamEvent?.Invoke($"EVENT:{eventType}|{eventData}");
                }
                else
                {
                    AppConfig.Log($"JSON has no 'type' property: {args.Data}");
                    onStreamEvent?.Invoke($"EVENT:unknown|{args.Data}");
                }
            }
            catch (JsonException ex)
            {
                _logger.LogError($"JSON parse error: {ex.Message}", LogSource.AI, ex.StackTrace);
                // Treat raw text as streaming content
                onStreamEvent?.Invoke(args.Data);
            }
        };

        process.ErrorDataReceived += (sender, args) =>
        {
            if (!string.IsNullOrEmpty(args.Data))
            {
                // Collect stderr but don't immediately treat as error
                // CLI tools often write informational messages to stderr
                stderrMessages.AppendLine(args.Data);

                // Limit stderr buffer to prevent memory bloat (keep last 10KB)
                const int maxStderrLength = 10240;
                if (stderrMessages.Length > maxStderrLength)
                {
                    var current = stderrMessages.ToString();
                    stderrMessages.Clear();
                    stderrMessages.Append(current.Substring(current.Length - maxStderrLength));
                }
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            // Create linked cancellation token with timeout
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(_config.CliTimeoutSeconds)); // Configurable timeout

            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Operation was cancelled (either by user or timeout)
            _logger.LogInfo("Gemini CLI operation cancelled - killing process", LogSource.AI);

            if (!process.HasExited)
            {
                try
                {
                    process.Kill();
                    await process.WaitForExitAsync(); // Wait for cleanup
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Error killing Gemini process: {ex.Message}", LogSource.AI, ex.StackTrace);
                }
            }

            throw; // Re-throw to let caller handle
        }

        // Only treat as error if:
        // 1. We got an error event from the JSON stream, OR
        // 2. Process exited with non-zero code AND we have no output
        var exitCode = process.ExitCode;
        var hasOutput = responseBuilder.Length > 0;
        var stderr = stderrMessages.ToString().Trim();

        _logger.LogInfo($"Exit Code: {exitCode}, Has Output: {hasOutput}, Has Error: {hasError}", LogSource.AI);
        if (!string.IsNullOrEmpty(stderr))
        {
            _logger.LogWarning($"Gemini stderr: {stderr}", LogSource.AI);
        }

        if (!hasError && exitCode != 0 && !hasOutput && !string.IsNullOrEmpty(stderr))
        {
            // Process failed and we have no output - show stderr as error
            hasError = true;
            responseBuilder.AppendLine($"CLI Error: {stderr}");
            _logger.LogError($"Gemini CLI process error (exit code {exitCode}): {stderr}", LogSource.AI);
        }

        var responseContent = responseBuilder.ToString().Trim();
        AppConfig.Log($"[Gemini] Response Length: {responseContent.Length}");
        Console.WriteLine($"[DEBUG] GeminiCliProvider.ExecuteAsync completed, response length: {responseContent.Length}, hasError: {hasError}");

        // Update config with current session ID
        if (!string.IsNullOrEmpty(currentSessionId))
        {
            _config.CurrentGeminiSessionId = currentSessionId;
        }
        // Session resumption disabled - always start fresh

                return new ChatMessage
                {
                    Role = hasError ? "System" : "Assistant",
                    Content = responseContent,
                    IsError = hasError,
                    Timestamp = DateTime.UtcNow,
                    SessionId = currentSessionId,
                };
            }
            catch (Exception ex) when (attempt < maxRetries)
            {
                _logger.LogWarning($"CLI execution failed (attempt {attempt}/{maxRetries}): {ex.Message}. Retrying...", LogSource.AI);
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), cancellationToken); // Exponential backoff
            }
            catch (Exception ex)
            {
                _logger.LogError($"CLI execution failed after {maxRetries} attempts: {ex.Message}", LogSource.AI, ex.StackTrace);
                return new ChatMessage
                {
                    Role = "System",
                    Content = $"Error: Failed to execute after {maxRetries} attempts: {ex.Message}",
                    IsError = true,
                    Timestamp = DateTime.UtcNow,
                };
            }
        }

        // This should never be reached, but just in case
        return new ChatMessage
        {
            Role = "System",
            Content = "Error: Unexpected execution failure",
            IsError = true,
            Timestamp = DateTime.UtcNow,
        };
    }

    private (string name, string args, string id) ParseToolCall(JsonElement jsonEvent)
    {
        var name = "unknown";
        var args = "{}";
        var id = Guid.NewGuid().ToString();

        var rawJson = jsonEvent.GetRawText();
        _logger.LogInfo($"Parsing tool call JSON: {rawJson}", LogSource.AI);

        // Check if this is OpenCode format (has "part" object)
        if (jsonEvent.TryGetProperty("part", out var partElement) && partElement.ValueKind == JsonValueKind.Object)
        {
            _logger.LogInfo("Detected OpenCode format with 'part' object", LogSource.AI);
            // OpenCode format
            var part = partElement;

            // Tool name is in part.tool
            if (part.TryGetProperty("tool", out var toolProp))
            {
                name = toolProp.GetString() ?? "unknown";
                _logger.LogInfo($"Found tool name in part.tool: '{name}'", LogSource.AI);
            }
            else
            {
                _logger.LogWarning("Could not find 'tool' property in part object", LogSource.AI);
            }

            // Parameters are in part.state.input
            if (part.TryGetProperty("state", out var stateProp) &&
                stateProp.ValueKind == JsonValueKind.Object &&
                stateProp.TryGetProperty("input", out var inputProp))
            {
                args = inputProp.GetRawText();
                _logger.LogInfo($"Found parameters in part.state.input: {args}", LogSource.AI);
            }
            else
            {
                _logger.LogWarning("Could not find 'state.input' in part object", LogSource.AI);
            }

            // Tool ID is in part.callID
            if (part.TryGetProperty("callID", out var callIdProp))
            {
                id = callIdProp.GetString() ?? Guid.NewGuid().ToString();
                _logger.LogInfo($"Found call ID in part.callID: '{id}'", LogSource.AI);
            }
            else
            {
                _logger.LogWarning("Could not find 'callID' in part object", LogSource.AI);
            }
        }
        else
        {
            _logger.LogInfo("No 'part' object found, trying Gemini format", LogSource.AI);
            // Gemini format (fallback)
            if (jsonEvent.TryGetProperty("tool_name", out var nameProp))
                name = nameProp.GetString() ?? "unknown";
            else if (jsonEvent.TryGetProperty("name", out var nameProp2))
                name = nameProp2.GetString() ?? "unknown";

            if (jsonEvent.TryGetProperty("parameters", out var argsProp))
                args = argsProp.GetRawText();
            else if (jsonEvent.TryGetProperty("args", out var argsProp2))
                args = argsProp2.GetRawText();

            if (jsonEvent.TryGetProperty("tool_id", out var idProp))
                id = idProp.GetString() ?? Guid.NewGuid().ToString();
            else if (jsonEvent.TryGetProperty("id", out var idProp2))
                id = idProp2.GetString() ?? Guid.NewGuid().ToString();
        }

        _logger.LogInfo($"Final parsed tool call: name='{name}', args='{args}', id='{id}'", LogSource.AI);

        return (name, args, id);
    }

    private static string EscapeArg(string arg)
    {
        // Escape backslashes first, then quotes
        return arg.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
