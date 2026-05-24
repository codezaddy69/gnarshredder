using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using CoreChatMessage = GnarShredder.Models.Core.ChatMessage;

public interface ICliProvider
{
    Task<CoreChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken,
        IReadOnlyList<CoreChatMessage>? history = null,
        string? systemPrompt = null);

    Task WarmupAsync(CancellationToken cancellationToken = default);
}
