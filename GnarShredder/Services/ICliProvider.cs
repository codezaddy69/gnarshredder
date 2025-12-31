using GnarShredder.Models;

namespace GnarShredder.Services;

public interface ICliProvider
{
    Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken);
}
