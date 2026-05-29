using System.Text;
using GnarShredder.Models.Console;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools;

public class DynamicSystemPromptBuilder
{
    private readonly ToolRegistry _registry;
    private readonly ConsoleLogger? _logger;

    private const int MaxPromptLength = 20480;

    public DynamicSystemPromptBuilder(ToolRegistry registry, ConsoleLogger? logger)
    {
        _registry = registry;
        _logger = logger;
    }

    public string Build(string? customSuffix = null)
    {
        var tools = _registry.GetAllTools();

        if (tools.Count == 0)
        {
            var empty = "You have no tools available in this session.";
            _logger?.LogInfo("Dynamic prompt built: no tools registered.", LogSource.AI);
            return empty;
        }

        var sb = new StringBuilder();
        sb.AppendLine("You have access to the following tools for browsing and searching the project:");
        sb.AppendLine();

        foreach (var tool in tools)
        {
            sb.AppendLine($"- `{tool.Name}()` — {tool.Description}");
        }

        sb.AppendLine();
        sb.AppendLine("When the user asks about the project structure, start by exploring directories,");
        sb.AppendLine("then read specific files. Use search tools (grep, glob) to find relevant code.");
        sb.AppendLine("Always verify file paths exist before reading.");
        sb.AppendLine();
        sb.AppendLine("To invoke a tool, use the function calling API. When you decide a tool is needed,");
        sb.AppendLine("respond with a function_call message containing the tool name and JSON arguments.");
        sb.AppendLine("The system will execute the tool and return the result in a tool role message.");
        sb.AppendLine("Always wait for the tool result before continuing the conversation.");

        if (!string.IsNullOrWhiteSpace(customSuffix))
        {
            sb.AppendLine();
            sb.Append(customSuffix);
        }

        var result = sb.ToString();

        if (result.Length > MaxPromptLength)
        {
            result = result[..MaxPromptLength] + "\n\n[System prompt truncated at 20KB]";
            _logger?.LogWarning("Dynamic prompt truncated at 20KB.", LogSource.AI);
        }

        _logger?.LogInfo($"Dynamic prompt built: {result.Length} chars, {tools.Count} tools.", LogSource.AI);
        return result;
    }
}
