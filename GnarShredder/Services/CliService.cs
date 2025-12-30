using System.Diagnostics;
using System.Text;
using System.Text.Json;
using GnarShredder.Models;

namespace GnarShredder.Services;

public class CliService
{
    private readonly string _cliPath;
    private readonly string _model;
    private readonly string _outputFormat;

    public CliService(string cliPath, string model, string outputFormat)
    {
        _cliPath = cliPath ?? "gemini";
        _model = model ?? "gemini-2.5-flash";
        _outputFormat = outputFormat ?? "stream-json";
    }

    public async Task<ChatMessage> ExecutePromptAsync(string prompt, string? currentDirectory = null, Action<string>? onStreamEvent = null)
    {
        var arguments = $"\"{EscapeArg(prompt)}\" --model {_model} --output-format {_outputFormat}";
        AppConfig.Log($"Executing CLI: {_cliPath} {arguments}");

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

        if (!string.IsNullOrEmpty(currentDirectory))
        {
            process.StartInfo.WorkingDirectory = currentDirectory;
            AppConfig.Log($"Working directory: {currentDirectory}");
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

            AppConfig.Log($"CLI stdout: {args.Data}");

            try
            {
                var jsonEvent = JsonSerializer.Deserialize<JsonElement>(args.Data);

                if (jsonEvent.TryGetProperty("type", out var typeProperty))
                {
                    var eventType = typeProperty.GetString();
                    AppConfig.Log($"JSON event type: {eventType}");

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
        await process.WaitForExitAsync();

        // Only treat as error if:
        // 1. We got an error event from the JSON stream, OR
        // 2. Process exited with non-zero code AND we have no output
        var exitCode = process.ExitCode;
        var hasOutput = responseBuilder.Length > 0;
        var stderr = stderrMessages.ToString().Trim();

        AppConfig.Log($"CLI Exit Code: {exitCode}, Has Output: {hasOutput}, Has Error: {hasError}");
        if (!string.IsNullOrEmpty(stderr))
        {
            AppConfig.Log($"CLI stderr: {stderr}");
        }

        if (!hasError && exitCode != 0 && !hasOutput && !string.IsNullOrEmpty(stderr))
        {
            // Process failed and we have no output - show stderr as error
            hasError = true;
            responseBuilder.AppendLine($"CLI Error: {stderr}");
        }

        var responseContent = responseBuilder.ToString().Trim();
        AppConfig.Log($"CLI Response Length: {responseContent.Length}");

        return new ChatMessage
        {
            Role = hasError ? "System" : "Assistant",
            Content = responseContent,
            IsError = hasError,
            Timestamp = DateTime.UtcNow
        };
    }

    private static string EscapeArg(string arg)
    {
        // Escape backslashes first, then quotes
        return arg.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
