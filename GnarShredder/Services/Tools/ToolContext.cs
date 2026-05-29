using GnarShredder.Models.Core;

namespace GnarShredder.Services.Tools;

public record ToolContext(
    Guid SessionId,
    string WorkingDirectory,
    AppConfig Config,
    CancellationToken CancellationToken,
    Action<string>? OnStreamEvent
);
