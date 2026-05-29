namespace GnarShredder.Services.Tools;

public record ToolAnnotations(
    bool ReadOnlyHint = true,
    bool DestructiveHint = false,
    bool IdempotentHint = false
);
