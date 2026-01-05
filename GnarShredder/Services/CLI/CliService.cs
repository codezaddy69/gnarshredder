using System;
using System.IO;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Models.Console;
using GnarShredder.Services.CLI;

public class CliService
{
    private readonly ICliProvider _provider;
    private readonly ConsoleLogger _logger;
    private readonly AppConfig _config;

    public string SessionId
    {
        get => (_provider as OpencodeCliProvider)?.SessionId ?? string.Empty;
        set { if (_provider is OpencodeCliProvider op) op.SessionId = value; }
    }

    public CliService(string cliPath, string model, string outputFormat, bool isOpencode, ConsoleLogger logger, AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(cliPath))
            throw new ArgumentException("CLI path cannot be empty", nameof(cliPath));

        if (!File.Exists(cliPath) && !cliPath.Contains("npx"))
            throw new InvalidOperationException($"CLI executable not found at path: {cliPath}");

        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));

        _provider = isOpencode
            ? new OpencodeCliProvider(cliPath, model, outputFormat, _logger, _config)
            : new GeminiCliProvider(cliPath, model, outputFormat, _logger, _config);
    }

    public Task<ChatMessage> ExecutePromptAsync(
        string prompt,
        string? currentDirectory = null,
        Action<string>? onStreamEvent = null,
        CancellationToken cancellationToken = default)
    {
#pragma warning disable CS8604 // Possible null reference argument - prompt is validated upstream
        Console.WriteLine($"[DEBUG] CliService.ExecutePromptAsync called with prompt length: {prompt?.Length}, directory: '{currentDirectory}'");
        return _provider.ExecuteAsync(prompt, currentDirectory, onStreamEvent, cancellationToken, _logger);
#pragma warning restore CS8604
    }
}
