using System.Text.Json;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools;

public interface ITool
{
    string Name { get; }
    string Description { get; }
    BinaryData InputSchema { get; }
    ToolAnnotations Annotations { get; }
    Task<ToolResult> ExecuteAsync(JsonElement arguments, ToolContext context, CancellationToken ct);
}
