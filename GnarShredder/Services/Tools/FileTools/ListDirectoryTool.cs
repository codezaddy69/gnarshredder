using System.IO;
using System.Text.Json;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools.FileTools;

public class ListDirectoryTool : ITool
{
    public string Name => "list_directory";
    public string Description => "List files and folders in a directory. Returns name, type (file/dir), size in bytes, and last modified date for each entry. Use this when the user asks what's in a folder or wants to browse the project structure.";
    public BinaryData InputSchema { get; }
    public ToolAnnotations Annotations => new(ReadOnlyHint: true);

    private readonly AppConfig _config;
    private readonly ConsoleLogger? _logger;

    private const int MaxEntries = 5000;

    public ListDirectoryTool(AppConfig config, ConsoleLogger? logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger;

        InputSchema = BinaryData.FromObjectAsJson(new
        {
            type = "object",
            properties = new
            {
                path = new
                {
                    type = "string",
                    description = "Path to the directory. Use a relative path from the project directory or an absolute path."
                }
            },
            required = new[] { "path" }
        });
    }

    public Task<ToolResult> ExecuteAsync(JsonElement arguments, ToolContext context, CancellationToken ct)
    {
        var path = arguments.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult(new ToolResult("Error: No path provided to list_directory tool.", IsError: true));
        }

        try
        {
            // SECURITY: Check raw path for traversal BEFORE normalization
            var normalizedInput = path.Replace('/', Path.DirectorySeparatorChar)
                                      .Replace('\\', Path.DirectorySeparatorChar);
            if (normalizedInput.Contains($"..{Path.DirectorySeparatorChar}") ||
                normalizedInput.StartsWith($"..{Path.DirectorySeparatorChar}") ||
                normalizedInput.Equals("..", StringComparison.Ordinal) ||
                normalizedInput.Equals($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                _logger?.LogWarning($"[SECURITY] Path traversal detected in raw path: {path}", LogSource.AI);
                return Task.FromResult(new ToolResult("Error: Path traversal detected ('..'). Access denied.", IsError: true));
            }

            // Resolve the full path
            string resolvedPath;
            if (Path.IsPathRooted(path))
            {
                resolvedPath = Path.GetFullPath(path);
            }
            else if (!string.IsNullOrEmpty(context.WorkingDirectory))
            {
                resolvedPath = Path.GetFullPath(Path.Combine(context.WorkingDirectory, path));
            }
            else
            {
                resolvedPath = Path.GetFullPath(path);
            }

            // SECURITY: Enforce project directory boundary
            if (!_config.AllowOutsideProjectRead && !string.IsNullOrEmpty(_config.ProjectDirectory))
            {
                var projectDir = Path.GetFullPath(_config.ProjectDirectory);
                if (!resolvedPath.StartsWith(projectDir, StringComparison.OrdinalIgnoreCase))
                {
                    _logger?.LogWarning($"[SECURITY] Blocked directory listing outside project: {resolvedPath}", LogSource.AI);
                    return Task.FromResult(new ToolResult($"Error: Access denied. Path '{path}' is outside the project directory.", IsError: true));
                }
            }

            if (!Directory.Exists(resolvedPath))
            {
                return Task.FromResult(new ToolResult($"Error: Directory not found: {resolvedPath}", IsError: true));
            }

            var entries = new List<object>();

            foreach (var dir in Directory.GetDirectories(resolvedPath))
            {
                if (entries.Count >= MaxEntries) break;
                var dirInfo = new DirectoryInfo(dir);
                entries.Add(new
                {
                    name = dirInfo.Name,
                    type = "directory",
                    size = (long)0,
                    lastModified = dirInfo.LastWriteTimeUtc.ToString("O")
                });
            }

            foreach (var file in Directory.GetFiles(resolvedPath))
            {
                if (entries.Count >= MaxEntries) break;
                var fileInfo = new FileInfo(file);
                entries.Add(new
                {
                    name = fileInfo.Name,
                    type = "file",
                    size = fileInfo.Length,
                    lastModified = fileInfo.LastWriteTimeUtc.ToString("O")
                });
            }

            var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            _logger?.LogInfo($"[TOOL] list_directory: {resolvedPath} ({entries.Count} entries)", LogSource.AI);
            return Task.FromResult(new ToolResult(json));
        }
        catch (UnauthorizedAccessException)
        {
            _logger?.LogWarning($"[TOOL] Access denied to directory: {path}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error: Access denied to directory: {path}", IsError: true));
        }
        catch (IOException ex)
        {
            _logger?.LogError($"[TOOL] list_directory IO error: {ex.Message}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error listing directory: {ex.Message}", IsError: true));
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[TOOL] list_directory unexpected error: {ex.Message}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error: Unexpected error listing directory: {ex.Message}", IsError: true));
        }
    }
}
