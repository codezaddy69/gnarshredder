using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;

namespace GnarShredder.Services.Tools.FileTools;

public class GrepSearchTool : ITool
{
    public string Name => "grep_search";
    public string Description => "Search file contents using a regular expression. Returns matching files with line numbers and context. Use this when the user asks to find code patterns, search for specific terms, or locate where functions/variables are used.";
    public BinaryData InputSchema { get; }
    public ToolAnnotations Annotations => new(ReadOnlyHint: true);

    private readonly AppConfig _config;
    private readonly ConsoleLogger? _logger;

    private const int MaxContextLines = 3;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    public GrepSearchTool(AppConfig config, ConsoleLogger? logger)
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
                    description = "Regular expression pattern to search for in file contents."
                },
                path = new
                {
                    type = "string",
                    description = "Directory to search in. Defaults to the project directory if not specified."
                },
                filePattern = new
                {
                    type = "string",
                    description = "Glob pattern for files to include (e.g. '*.cs', '*.md'). Defaults to '*' (all files)."
                },
                maxResults = new
                {
                    type = "number",
                    description = "Maximum number of matching files to return. Defaults to project setting."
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
            return Task.FromResult(new ToolResult("Error: No pattern provided to grep_search tool.", IsError: true));
        }

        var path = arguments.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;
        var filePattern = arguments.TryGetProperty("filePattern", out var fpProp) ? fpProp.GetString() ?? "*" : "*";
        var maxResults = arguments.TryGetProperty("maxResults", out var mrProp) ? mrProp.GetInt32() : _config.SearchMaxResults;

        try
        {
            // Determine search root directory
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
                    _logger?.LogWarning($"[SECURITY] Blocked grep outside project: {searchRoot}", LogSource.AI);
                    return Task.FromResult(new ToolResult("Error: Search path is outside the project directory.", IsError: true));
                }
            }

            if (!Directory.Exists(searchRoot))
            {
                return Task.FromResult(new ToolResult($"Error: Directory not found: {searchRoot}", IsError: true));
            }

            var regex = new Regex(pattern, RegexOptions.Compiled | RegexOptions.Multiline, RegexTimeout);
            var results = new List<object>();
            var fileCount = 0;
            var matchCount = 0;

            foreach (var file in Directory.EnumerateFiles(searchRoot, filePattern, SearchOption.AllDirectories))
            {
                if (results.Count >= maxResults) break;
                ct.ThrowIfCancellationRequested();

                try
                {
                    var fileInfo = new FileInfo(file);

                    // Skip files larger than the configured max size
                    if (fileInfo.Length > _config.SearchMaxFileSize) continue;

                    // Skip binary files — scan first 8KB for null bytes
                    if (IsBinaryFile(file)) continue;

                    // Read lines and search
                    var lines = File.ReadAllLines(file, Encoding.UTF8);
                    var matches = new List<object>();

                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (regex.IsMatch(lines[i]))
                        {
                            var startContext = Math.Max(0, i - MaxContextLines);
                            var endContext = Math.Min(lines.Length - 1, i + MaxContextLines);
                            var contextLines = new List<string>();

                            for (int j = startContext; j <= endContext; j++)
                            {
                                var prefix = j == i ? ">" : " ";
                                contextLines.Add($"{prefix} {j + 1}: {lines[j]}");
                            }

                            matches.Add(new
                            {
                                line = i + 1,
                                content = lines[i].Trim(),
                                context = string.Join("\n", contextLines)
                            });

                            matchCount++;
                        }
                    }

                    if (matches.Count > 0)
                    {
                        results.Add(new
                        {
                            file = file,
                            matches = matches
                        });
                        fileCount++;
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    _logger?.LogWarning($"[TOOL] grep_search regex timeout on: {file}", LogSource.AI);
                }
                catch (UnauthorizedAccessException ex)
                {
                    _logger?.LogWarning($"[TOOL] grep_search access denied: {ex.Message}", LogSource.AI);
                }
                catch (IOException ex)
                {
                    _logger?.LogWarning($"[TOOL] grep_search IO error: {ex.Message}", LogSource.AI);
                }
            }

            if (results.Count == 0)
            {
                return Task.FromResult(new ToolResult($"No matches found for pattern: {pattern}"));
            }

            var output = new
            {
                pattern,
                matchedFiles = fileCount,
                totalMatches = matchCount,
                results
            };

            var json = JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true });
            _logger?.LogInfo($"[TOOL] grep_search: pattern='{pattern}' ({fileCount} files, {matchCount} matches)", LogSource.AI);
            return Task.FromResult(new ToolResult(json, StructuredData: JsonDocument.Parse(json).RootElement));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(new ToolResult("Error: Search was cancelled.", IsError: true));
        }
        catch (ArgumentException ex) when (ex.Message.Contains("parsing"))
        {
            return Task.FromResult(new ToolResult($"Error: Invalid regex pattern '{pattern}'. {ex.Message}", IsError: true));
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[TOOL] grep_search error: {ex.Message}", LogSource.AI);
            return Task.FromResult(new ToolResult($"Error during search: {ex.Message}", IsError: true));
        }
    }

    private static bool IsBinaryFile(string filePath)
    {
        try
        {
            byte[] header = new byte[8192];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 8192);
            int bytesRead = fs.Read(header, 0, header.Length);

            for (int i = 0; i < bytesRead; i++)
            {
                if (header[i] == 0) return true;
            }
            return false;
        }
        catch
        {
            return true;
        }
    }
}
