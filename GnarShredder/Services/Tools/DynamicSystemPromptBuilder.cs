using System.Text;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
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

    public string Build(string? customSuffix = null, AppConfig? config = null)
    {
        var allTools = _registry.GetAllTools();
        var tools = config != null
            ? allTools.Where(t => IsToolEnabled(t, config)).ToList()
            : allTools;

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
        sb.AppendLine("To invoke a tool, respond with EXACTLY one JSON object on its own line:");
        sb.AppendLine("{\"tool\": \"tool_name\", \"arguments\": {\"arg1\": \"val1\"}}");
        sb.AppendLine();
        sb.AppendLine("For example, to list the current directory:");
        sb.AppendLine("{\"tool\": \"list_directory\", \"arguments\": {\"path\": \".\"}}");
        sb.AppendLine();
        sb.AppendLine("The system will parse this JSON, execute the tool, and return the result.");
        sb.AppendLine("Only invoke one tool at a time. Wait for the result before continuing.");
        sb.AppendLine("Make sure the JSON is valid and on a single line.");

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

    private static bool IsToolEnabled(ITool tool, AppConfig config)
    {
        return tool.Name switch
        {
            "grep_search" => config.EnableGrepSearch,
            "glob_search" => config.EnableGlobSearch,
            "find_file" => config.EnableFindFile,
            _ => true
        };
    }
}
