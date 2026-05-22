using System;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using CoreChatMessage = GnarShredder.Models.Core.ChatMessage;

namespace GnarShredder.Services.CLI;

/// <summary>
/// Thin wrapper around an <see cref="ICliProvider"/> implementation.
/// The provider does the heavy lifting (HTTP call, streaming, etc.).
/// </summary>
public class CliService
{
    private readonly ICliProvider _provider;
    private readonly ConsoleLogger _logger;
    private readonly AppConfig _config;

    public CliService(ICliProvider provider, ConsoleLogger logger, AppConfig config)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Executes a prompt using the underlying provider.
    /// </summary>
    public Task<CoreChatMessage> ExecutePromptAsync(
        string prompt,
        string? currentDirectory = null,
        Action<string>? onStreamEvent = null,
        CancellationToken cancellationToken = default)
    {
        // Forward directly to the provider – no path validation needed.
        return _provider.ExecuteAsync(prompt, currentDirectory ?? string.Empty, onStreamEvent, cancellationToken);
    }
}
