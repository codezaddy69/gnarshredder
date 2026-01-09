using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;

public interface ICliProvider
{
    Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken,
        ConsoleLogger logger);
}
