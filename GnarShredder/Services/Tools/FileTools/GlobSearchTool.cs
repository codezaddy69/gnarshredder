using System.IO;
using System.Text.Json;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools.FileTools;

public class GlobSearchTool : ITool
{
    public string Name => "glob_search";
    public string Description => "Find files and directories matching a glob pattern (e.g. '**/*ViewModel.cs', 'src/**/*.md'). Use this when the user wants to find files by name pattern across the project.";
    public BinaryData InputSchema { get; }
    public ToolAnnotations Annotations => new(ReadOnlyHint: true);

    private readonly AppConfig _config;
    private readonly ConsoleLogger? _logger;

    public GlobSearchTool(AppConfig config, ConsoleLogger? logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _logger = logger;

        InputSchema = BinaryData.FromObjectAsJson(new
        {
            type = "object",
            properties = new
            {
                pattern = new
                {
                    type = "string",
                    description = "Glob pattern to match file names (e.g. '**/*.cs', 'src/**/test*'). Use ** for recursive directories, * for wildcard."
                },
                path = new
                {
                    type = "string",
                    description = "Directory to search in. Defaults to the project directory if not specified."
                }
            },
            required = new[] { "pattern" }
        });
    }

    public Task<ToolResult> ExecuteAsync(JsonElement arguments, ToolContext context, CancellationToken ct)
    {
        var pattern = arguments.TryGetProperty("pattern", out var patternProp) ? patternProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return Task.FromResult(new ToolResult("Error: No pattern provided to glob_search tool.", IsError: true));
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
                    _logger?.LogWarning($"[SECURITY] Blocked glob outside project: {searchRoot}", LogSource.AI);
                    return Task.FromResult(new ToolResult("Error: Search path is outside the project directory.", IsError: true));
                }
            }

            if (!Directory.Exists(searchRoot))
            {
                return Task.FromResult(new ToolResult($"Error: Directory not found: {searchRoot}", IsError: true));
            }

            // Replaces ** with a recursive marker, * with a non-recursive wildcard
            // Uses Directory.EnumerateFiles with the pattern split on /**
            var results = new List<object>();
            var count = 0;
            var maxResults = _config.SearchMaxResults;

            if (pattern.Contains("**"))
            {
                // Recursive glob — split on /**/ and search
                var parts = pattern.Split(new[] { "**" }, StringSplitOptions.None);
                if (parts.Length == 2)
                {
                    var dirPattern = parts[0].TrimEnd('\\', '/');
                    var filePattern = parts[1].TrimStart('\\', '/');
                    var dirs = new[] { searchRoot };

                    if (!string.IsNullOrEmpty(dirPattern))
                    {
                        dirs = System.IO.Directory.GetDirectories(
                            Path.GetDirectoryName(Path.Combine(searchRoot, dirPattern)) ?? searchRoot,
                            Path.GetFileName(dirPattern) ?? "*",
                            SearchOption.AllDirectories);
                    }
                    else
                    {
                        dirs = System.IO.Directory.GetDirectories(searchRoot, "*", SearchOption.AllDirectories);
                        dirs = new[] { searchRoot }.Concat(dirs).ToArray();
                    }

                    var partsToSearch = dirs;
                    foreach (var dir in dirs)
                    {
                        if (count >= maxResults) break;
                        ct.ThrowIfCancellationRequested();
                        AddGlobResults(dir, filePattern, results, ref count, maxResults, _logger);
                    }
                    var remainingDirs = dirs;
                }
                else
                {
                    AddGlobResults(searchRoot, pattern.Replace("**", "*"), results, ref count, maxResults, _logger);
                }
            }
            else
            {
                // Non-recursive glob — search just the root directory
                AddGlobResults(searchRoot, pattern, results, ref count, maxResults, _logger);
            }

            if (results.Count == 0)
            {
                return Task.FromResult(new ToolResult($"No files found matching pattern: {pattern}"));
            }

            var output = new { pattern = pattern, total = results.Count, files = results };
            var json = JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true });
            _logger?.LogInfo($"[TOOL] glob_search: pattern='{pattern}' ({results.Count} files)", LogSource.AI);
            return Task.FromResult(new ToolResult(json, StructuredData: JsonDocument.Parse(json).RootElement));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(new ToolResult("Error: Search was cancelled.", IsError: true));
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[TOOL] glob_search error: {ex.Message}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error during glob search: {ex.Message}", IsError: true));
        }
    }

    private static void AddGlobResults(string directory, string filePattern, List<object> results, ref int count, int maxResults, ConsoleLogger? logger)
    {
        try
        {
            // Search files
            foreach (var file in System.IO.Directory.GetFiles(directory, filePattern))
            {
                if (count >= maxResults) return;
                var fi = new FileInfo(file);
                results.Add(new
                {
                    name = fi.Name,
                    fullPath = fi.FullName,
                    type = "file",
                    extension = fi.Extension,
                    size = fi.Length,
                    lastModified = fi.LastWriteTimeUtc.ToString("O")
                });
                count++;
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            logger?.LogWarning($"[TOOL] glob_search access denied: {ex.Message}", LogSource.AI);
        }
        catch (DirectoryNotFoundException ex)
        {
            logger?.LogWarning($"[TOOL] glob_search dir not found: {ex.Message}", LogSource.AI);
        }
    }
}
