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
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _cliPath,
                Arguments = $"--prompt \"{EscapeArg(prompt)}\" --model {_model} --output-format {_outputFormat}",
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
        }

        var responseBuilder = new StringBuilder();
        var hasError = false;

        process.OutputDataReceived += (sender, args) =>
        {
            if (string.IsNullOrEmpty(args.Data))
            {
                return;
            }

            try
            {
                var jsonEvent = JsonSerializer.Deserialize<JsonElement>(args.Data);

                if (jsonEvent.TryGetProperty("type", out var typeProperty))
                {
                    var eventType = typeProperty.GetString();

                    switch (eventType)
                    {
                        case "message":
                            if (jsonEvent.TryGetProperty("content", out var content))
                            {
                                var contentText = content.GetString() ?? string.Empty;
                                if (!string.IsNullOrEmpty(contentText))
                                {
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
                    }
                }
            }
            catch (JsonException)
            {
                onStreamEvent?.Invoke(args.Data);
            }
        };

        process.ErrorDataReceived += (sender, args) =>
        {
            if (!string.IsNullOrEmpty(args.Data))
            {
                hasError = true;
                onStreamEvent?.Invoke($"[System Error: {args.Data}]");
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();

        return new ChatMessage
        {
            Role = hasError ? "System" : "Assistant",
            Content = responseBuilder.ToString().Trim(),
            IsError = hasError,
            Timestamp = DateTime.UtcNow
        };
    }

    private static string EscapeArg(string arg)
    {
        return arg.Replace("\"", "\\\"");
    }
}
