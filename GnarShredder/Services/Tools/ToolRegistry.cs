using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using OpenAI.Chat;

namespace GnarShredder.Services.Tools;

public class ToolRegistry
{
    private readonly Dictionary<string, ITool> _tools = new(StringComparer.Ordinal);
    private readonly ConsoleLogger? _logger;

    public ToolRegistry(IEnumerable<ITool> tools, ConsoleLogger? logger)
    {
        _logger = logger;
        foreach (var tool in tools)
        {
            Register(tool);
        }
    }

    public void Register(ITool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);

        if (string.IsNullOrWhiteSpace(tool.Name))
            throw new ArgumentException("Tool name cannot be null or whitespace.", nameof(tool));

        if (!_tools.TryAdd(tool.Name, tool))
            throw new InvalidOperationException($"A tool with the name '{tool.Name}' is already registered.");

        _logger?.LogInfo($"Tool registered: {tool.Name}", LogSource.AI);
    }

    public ITool? GetTool(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            _logger?.LogWarning("Tool lookup attempted with null or empty name.", LogSource.AI);
            return null;
        }

        if (_tools.TryGetValue(name, out var tool))
            return tool;

        _logger?.LogWarning($"Tool not found: '{name}'", LogSource.AI);
        return null;
    }

    public IReadOnlyList<ITool> GetAllTools()
    {
        return _tools.Values.ToList();
    }

    public List<ChatTool> GetOpenAITools(AppConfig config)
    {
        var result = new List<ChatTool>(_tools.Count);

        foreach (var tool in _tools.Values)
        {
            if (!IsToolEnabled(tool, config)) continue;

            result.Add(ChatTool.CreateFunctionTool(
                functionName: tool.Name,
                functionDescription: tool.Description,
                functionParameters: tool.InputSchema));
        }

        _logger?.LogInfo($"Generated {result.Count} OpenAI tool definitions.", LogSource.AI);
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
