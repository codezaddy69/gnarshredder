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

    public GeminiCliProvider(string cliPath, string model, string outputFormat, ConsoleLogger logger)
    {
        _cliPath = cliPath ?? "gemini";
        _model = model ?? "gemini-2.5-flash";
        _outputFormat = outputFormat ?? "stream-json";
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken,
        ConsoleLogger logger)
    {
        Console.WriteLine($"[DEBUG] GeminiCliProvider.ExecuteAsync started");
        var arguments = $"\"{EscapeArg(prompt)}\" --model {_model} --output-format {_outputFormat}";
        _logger.LogInfo($"Executing Gemini CLI: {_cliPath} {arguments}", LogSource.AI);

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
                    var eventType = typeProperty.GetString();
                    AppConfig.Log($"[Gemini] JSON event type: {eventType}");

                    string eventData = string.Empty;

                    switch (eventType)
                    {
                        case "init":
                            var sessionId = jsonEvent.TryGetProperty("session_id", out var sid) ? sid.GetString() ?? "unknown" : "unknown";
                            var model = jsonEvent.TryGetProperty("model", out var mdl) ? mdl.GetString() ?? "unknown" : "unknown";
                            eventData = $"{sessionId}|{model}";
                            break;

                        case "message":
                            var role = jsonEvent.TryGetProperty("role", out var roleProperty) ? roleProperty.GetString() ?? "unknown" : "unknown";
                            var contentText = jsonEvent.TryGetProperty("content", out var content) ? content.GetString() ?? string.Empty : string.Empty;
                            eventData = $"{role}|{contentText}";
                            // Keep streaming for assistant messages
                            if (role == "assistant" && !string.IsNullOrEmpty(contentText))
                            {
                                responseBuilder.AppendLine(contentText);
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
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            // Create linked cancellation token with timeout
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(60)); // 60 second timeout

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

        return new ChatMessage
        {
            Role = hasError ? "System" : "Assistant",
            Content = responseContent,
            IsError = hasError,
            Timestamp = DateTime.UtcNow,
            SessionId = null, // Gemini doesn't provide session IDs
            MessageId = null,
            TokenCount = 0, // Default to 0 since Gemini doesn't provide token count
            Cost = 0
        };
    }

    private (string name, string args, string id) ParseToolCall(JsonElement jsonEvent)
    {
        var name = "unknown";
        var args = "{}";
        var id = Guid.NewGuid().ToString();

        if (jsonEvent.TryGetProperty("tool_name", out var nameProp))
            name = nameProp.GetString() ?? "unknown";

        if (jsonEvent.TryGetProperty("parameters", out var argsProp))
            args = argsProp.GetRawText();

        if (jsonEvent.TryGetProperty("tool_id", out var idProp))
            id = idProp.GetString() ?? Guid.NewGuid().ToString();

        return (name, args, id);
    }

    private static string EscapeArg(string arg)
    {
        // Escape backslashes first, then quotes
        return arg.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
