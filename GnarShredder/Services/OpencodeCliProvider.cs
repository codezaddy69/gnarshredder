using System.Diagnostics;
using System.Text;
using System.Text.Json;
using GnarShredder.Models;

namespace GnarShredder.Services;

public class OpencodeCliProvider : ICliProvider
{
    private readonly string _cliPath;
    private readonly string _model;
    private readonly string _outputFormat;

    public OpencodeCliProvider(string cliPath, string model, string outputFormat)
    {
        _cliPath = cliPath ?? "opencode";
        _model = model ?? "google/gemini-2.0-flash";
        _outputFormat = outputFormat ?? "stream-json";
    }

    public async Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken)
    {
        // OpenCode format: opencode run -m provider/model --format json "prompt"
        var formatFlag = _outputFormat == "stream-json" ? "--format json" : "";
        var arguments = $"run -m {_model} {formatFlag} \"{EscapeArg(prompt)}\"".Trim();
        AppConfig.Log($"[OpenCode] Executing CLI: {_cliPath} {arguments}");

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

        // Metadata tracking for status bar
        var sessionId = string.Empty;
        var messageId = string.Empty;
        var tokenCount = 0;
        var cost = 0.0;

        process.OutputDataReceived += (sender, args) =>
        {
            if (string.IsNullOrEmpty(args.Data))
            {
                return;
            }

            AppConfig.Log($"[OpenCode] stdout: {args.Data}");

            // Try to parse as JSON first (for --format json output)
            try
            {
                var jsonEvent = JsonSerializer.Deserialize<JsonElement>(args.Data);

                // OpenCode JSON format: type at top level, content at part.text
                if (jsonEvent.TryGetProperty("type", out var typeProperty))
                {
                    var eventType = typeProperty.GetString();
                    AppConfig.Log($"[OpenCode] JSON event type: {eventType}");

                    switch (eventType)
                    {
                        case "text":
                            // Capture session and message IDs
                            if (jsonEvent.TryGetProperty("sessionID", out var sessId))
                            {
                                sessionId = sessId.GetString() ?? string.Empty;
                            }

                            // Extract actual message from part.text
                            if (jsonEvent.TryGetProperty("part", out var partProperty))
                            {
                                if (partProperty.TryGetProperty("messageID", out var msgId))
                                {
                                    messageId = msgId.GetString() ?? string.Empty;
                                }

                                if (partProperty.TryGetProperty("text", out var textProperty))
                                {
                                    var textContent = textProperty.GetString() ?? string.Empty;
                                    if (!string.IsNullOrEmpty(textContent))
                                    {
                                        AppConfig.Log($"Message text: {textContent}");
                                        responseBuilder.AppendLine(textContent);
                                        onStreamEvent?.Invoke(textContent);
                                    }
                                }
                            }
                            break;

                        case "step_start":
                            // Metadata - ignore but log
                            AppConfig.Log($"[OpenCode] Metadata event: {eventType}");
                            break;

                        case "step_finish":
                            // Capture token usage and cost
                            AppConfig.Log($"[OpenCode] Metadata event: {eventType}");
                            if (jsonEvent.TryGetProperty("part", out var finishPart))
                            {
                                if (finishPart.TryGetProperty("cost", out var costProp))
                                {
                                    cost = costProp.GetDouble();
                                    AppConfig.Log($"[OpenCode] Cost: {cost}");
                                }

                                if (finishPart.TryGetProperty("tokens", out var tokensProp))
                                {
                                    // Try to extract total token count
                                    if (tokensProp.TryGetProperty("total", out var totalTokens))
                                    {
                                        tokenCount = totalTokens.GetInt32();
                                        AppConfig.Log($"[OpenCode] Tokens: {tokenCount}");
                                    }
                                }
                            }
                            break;

                        case "error":
                            // Handle error events
                            if (jsonEvent.TryGetProperty("part", out var errorPart) &&
                                errorPart.TryGetProperty("message", out var errorMessage))
                            {
                                hasError = true;
                                var errorText = errorMessage.GetString() ?? "Unknown error";
                                responseBuilder.AppendLine($"Error: {errorText}");
                                onStreamEvent?.Invoke($"[Error: {errorText}]");
                            }
                            break;

                        default:
                            AppConfig.Log($"Unknown event type: {eventType}");
                            break;
                    }
                }
                else
                {
                    AppConfig.Log($"JSON has no 'type' property: {args.Data}");
                    // Treat as raw content
                    responseBuilder.AppendLine(args.Data);
                    onStreamEvent?.Invoke(args.Data);
                }
            }
            catch (JsonException ex)
            {
                AppConfig.Log($"JSON parse error (treating as plain text): {ex.Message}");
                // Not JSON - treat as plain text output
                responseBuilder.AppendLine(args.Data);
                onStreamEvent?.Invoke(args.Data);
            }
        };

        process.ErrorDataReceived += (sender, args) =>
        {
            if (!string.IsNullOrEmpty(args.Data))
            {
                // Collect stderr but don't immediately treat as error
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
            AppConfig.Log("[OpenCode] CLI operation cancelled - killing process");

            if (!process.HasExited)
            {
                try
                {
                    process.Kill();
                    await process.WaitForExitAsync(); // Wait for cleanup
                }
                catch (Exception ex)
                {
                    AppConfig.Log($"Error killing process: {ex.Message}");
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

        AppConfig.Log($"[OpenCode] Exit Code: {exitCode}, Has Output: {hasOutput}, Has Error: {hasError}");
        if (!string.IsNullOrEmpty(stderr))
        {
            AppConfig.Log($"[OpenCode] stderr: {stderr}");
        }

        if (!hasError && exitCode != 0 && !hasOutput && !string.IsNullOrEmpty(stderr))
        {
            // Process failed and we have no output - show stderr as error
            hasError = true;
            responseBuilder.AppendLine($"CLI Error: {stderr}");
        }

        var responseContent = responseBuilder.ToString().Trim();
        AppConfig.Log($"[OpenCode] Response Length: {responseContent.Length}");

        return new ChatMessage
        {
            Role = hasError ? "System" : "Assistant",
            Content = responseContent,
            IsError = hasError,
            Timestamp = DateTime.UtcNow,
            SessionId = sessionId,
            MessageId = messageId,
            TokenCount = tokenCount > 0 ? tokenCount : null,
            Cost = cost > 0 ? cost : null
        };
    }

    private static string EscapeArg(string arg)
    {
        // Escape backslashes first, then quotes
        return arg.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
