using System.IO;
using System.Text.Json;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools.FileTools;

public class FindFileTool : ITool
{
    public string Name => "find_file";
    public string Description => "Quick file name lookup across the project. Searches by filename or partial name match. Use this when the user asks where a specific file is or wants to locate something by name.";
    public BinaryData InputSchema { get; }
    public ToolAnnotations Annotations => new(ReadOnlyHint: true);

    private readonly AppConfig _config;
    private readonly ConsoleLogger? _logger;

    public FindFileTool(AppConfig config, ConsoleLogger? logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger;

        InputSchema = BinaryData.FromObjectAsJson(new
        {
            type = "object",
            properties = new
            {
                name = new
                {
                    type = "string",
                    description = "Filename or partial name to search for. Case-insensitive matching."
                },
                path = new
                {
                    type = "string",
                    description = "Directory to search in. Defaults to the project directory if not specified."
                }
            },
            required = new[] { "name" }
        });
    }

    public Task<ToolResult> ExecuteAsync(JsonElement arguments, ToolContext context, CancellationToken ct)
    {
        var name = arguments.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult(new ToolResult("Error: No name provided to find_file tool.", IsError: true));
        }

        var path = arguments.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;

        try
        {
            string searchRoot;
            if (!string.IsNullOrWhiteSpace(path))
            {
                searchRoot = Path.IsPathRooted(path) ? Path.GetFullPath(path)
                    : Path.GetFullPath(Path.Combine(context.WorkingDirectory, path));
            }
            else
            {
                searchRoot = context.WorkingDirectory;
            }

            // SECURITY: Enforce project directory boundary
            if (!_config.AllowOutsideProjectRead && !string.IsNullOrEmpty(_config.ProjectDirectory))
            {
                var projectDir = Path.GetFullPath(_config.ProjectDirectory);
                if (!searchRoot.StartsWith(projectDir, StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogWarning($"[SECURITY] Blocked find_file outside project: {searchRoot}", LogSource.AI);
                    return Task.FromResult(new ToolResult("Error: Search path is outside the project directory.", IsError: true));
                }
            }

            if (!Directory.Exists(searchRoot))
            {
                return Task.FromResult(new ToolResult($"Error: Directory not found: {searchRoot}", IsError: true));
            }

            var maxResults = Math.Min(_config.SearchMaxResults, 100);
            var results = new List<object>();
            var count = 0;

            foreach (var file in Directory.EnumerateFiles(searchRoot, "*", SearchOption.AllDirectories))
            {
                if (count >= maxResults) break;
                ct.ThrowIfCancellationRequested();

                var fileName = Path.GetFileName(file);
                if (fileName.Contains(name, StringComparison.OrdinalIgnoreCase))
                {
                    var fi = new FileInfo(file);
                    results.Add(new
                    {
                        name = fileName,
                        fullPath = fi.FullName,
                        directory = fi.DirectoryName,
                        extension = fi.Extension,
                        size = fi.Length,
                        lastModified = fi.LastWriteTimeUtc.ToString("O")
                    });
                    count++;
                }
            }

            if (results.Count == 0)
            {
                return Task.FromResult(new ToolResult($"No files found matching name: {name}"));
            }

            var output = new { query = name, total = results.Count, files = results };
            var json = JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true });
            _logger?.LogInfo($"[TOOL] find_file: name='{name}' ({results.Count} files)", LogSource.AI);
            return Task.FromResult(new ToolResult(json, StructuredData: JsonDocument.Parse(json).RootElement));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(new ToolResult("Error: Search was cancelled.", IsError: true));
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[TOOL] find_file error: {ex.Message}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error finding files: {ex.Message}", IsError: true));
        }
    }
}
