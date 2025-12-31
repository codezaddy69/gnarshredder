using System.Diagnostics;
using System.Text;
using System.Text.Json;
using GnarShredder.Models;

namespace GnarShredder.Services;

public class GeminiCliProvider : ICliProvider
{
    private readonly string _cliPath;
    private readonly string _model;
    private readonly string _outputFormat;

    public GeminiCliProvider(string cliPath, string model, string outputFormat)
    {
        _cliPath = cliPath ?? "gemini";
        _model = model ?? "gemini-2.5-flash";
        _outputFormat = outputFormat ?? "stream-json";
    }

    public async Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken)
    {
        var arguments = $"\"{EscapeArg(prompt)}\" --model {_model} --output-format {_outputFormat}";
        AppConfig.Log($"[Gemini] Executing CLI: {_cliPath} {arguments}");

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

                    switch (eventType)
                    {
                        case "message":
                            // Check role - only show assistant messages
                            if (jsonEvent.TryGetProperty("role", out var roleProperty))
                            {
                                var role = roleProperty.GetString();
                                if (role != "assistant")
                                {
                                    AppConfig.Log($"Skipping message with role: {role}");
                                    break;
                                }
                            }

                            if (jsonEvent.TryGetProperty("content", out var content))
                            {
                                var contentText = content.GetString() ?? string.Empty;
                                if (!string.IsNullOrEmpty(contentText))
                                {
                                    AppConfig.Log($"Message content: {contentText}");
                                    responseBuilder.AppendLine(contentText);
                                    onStreamEvent?.Invoke(contentText);
                                }
                            }
                            break;

                        case "error":
                            if (jsonEvent.TryGetProperty("message", out var errorMessage))
                            {
                                hasError = true;
                                var errorText = errorMessage.GetString() ?? "Unknown error";
                                responseBuilder.AppendLine($"Error: {errorText}");
                                onStreamEvent?.Invoke($"[Error: {errorText}]");
                            }
                            break;

                        case "tool_use":
                            if (jsonEvent.TryGetProperty("tool_name", out var toolName))
                            {
                                onStreamEvent?.Invoke($"[Tool: {toolName.GetString() ?? "Unknown"}]");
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
                }
            }
            catch (JsonException ex)
            {
                AppConfig.Log($"JSON parse error: {ex.Message}");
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
            AppConfig.Log("[Gemini] CLI operation cancelled - killing process");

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

        AppConfig.Log($"[Gemini] Exit Code: {exitCode}, Has Output: {hasOutput}, Has Error: {hasError}");
        if (!string.IsNullOrEmpty(stderr))
        {
            AppConfig.Log($"[Gemini] stderr: {stderr}");
        }

        if (!hasError && exitCode != 0 && !hasOutput && !string.IsNullOrEmpty(stderr))
        {
            // Process failed and we have no output - show stderr as error
            hasError = true;
            responseBuilder.AppendLine($"CLI Error: {stderr}");
        }

        var responseContent = responseBuilder.ToString().Trim();
        AppConfig.Log($"[Gemini] Response Length: {responseContent.Length}");

        return new ChatMessage
        {
            Role = hasError ? "System" : "Assistant",
            Content = responseContent,
            IsError = hasError,
            Timestamp = DateTime.UtcNow,
            SessionId = null, // Gemini doesn't provide session IDs
            MessageId = null,
            TokenCount = null, // Could be extracted if Gemini provides it
            Cost = null
        };
    }

    private static string EscapeArg(string arg)
    {
        // Escape backslashes first, then quotes
        return arg.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
