using System.Text.Json;

namespace GnarShredder.Services.Tools;

public record ToolResult(
    string Content,
    JsonElement? StructuredData = null,
    bool IsError = false
);
