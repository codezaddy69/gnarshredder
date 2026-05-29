using System.Diagnostics;
using System.IO;
using System.Text.Json;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Tools;

namespace GnarShredder.Services.Tools.FileTools;

public class ReadFileTool : ITool
{
    public string Name => "read_file";
    public string Description => "Read a file from disk and return its contents. Use this when you need to examine code, configuration files, or any text file the user asks about.";
    public BinaryData InputSchema { get; }
    public ToolAnnotations Annotations => new(ReadOnlyHint: true);

    private readonly AppConfig _config;
    private readonly ConsoleLogger? _logger;

    public ReadFileTool(AppConfig config, ConsoleLogger? logger)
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
                    description = "Path to the file. Use a relative path from the project directory or an absolute path."
                }
            },
            required = new[] { "path" }
        });
    }

    public async Task<ToolResult> ExecuteAsync(JsonElement arguments, ToolContext context, CancellationToken ct)
    {
        var path = arguments.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(path))
        {
            return new ToolResult("Error: No path provided to read_file tool.", IsError: true);
        }

        try
        {
            // SECURITY: Check raw path for traversal BEFORE normalization.
            // Path.GetFullPath resolves ".." into parent directory references,
            // making post-normalization checks useless.
            var normalizedInput = path.Replace('/', Path.DirectorySeparatorChar)
                                      .Replace('\\', Path.DirectorySeparatorChar);
            if (normalizedInput.Contains($"..{Path.DirectorySeparatorChar}") ||
                normalizedInput.StartsWith($"..{Path.DirectorySeparatorChar}") ||
                normalizedInput.Equals("..", StringComparison.Ordinal) ||
                normalizedInput.Equals($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                _logger?.LogWarning($"[SECURITY] Path traversal detected in raw path: {path}", LogSource.AI);
                return new ToolResult($"Error: Path traversal detected ('..'). Access denied.", IsError: true);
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
                    _logger?.LogWarning($"[SECURITY] Blocked read outside project: {resolvedPath}", LogSource.AI);
                    return new ToolResult($"Error: Access denied. File '{path}' is outside the project directory.", IsError: true);
                }
            }

            // GUARD: File existence
            var fileInfo = new FileInfo(resolvedPath);
            if (!fileInfo.Exists)
            {
                return new ToolResult($"Error: File not found: {resolvedPath}", IsError: true);
            }

            // GUARD: Max file size — prevents OOM from accidentally reading gigabyte files
            if (fileInfo.Length > _config.SearchMaxFileSize)
            {
                var sizeMb = fileInfo.Length / (1024.0 * 1024.0);
                _logger?.LogWarning($"[TOOL] File too large: {resolvedPath} ({sizeMb:F1} MB)", LogSource.AI);
                return new ToolResult($"Error: File too large ({sizeMb:F1} MB). Maximum allowed: {_config.SearchMaxFileSize / (1024 * 1024)} MB.", IsError: true);
            }

            // GUARD: Binary file detection — scan first 8KB for null bytes
            byte[] header = new byte[8192];
            int headerBytesRead;
            using (var fs = new FileStream(resolvedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 8192))
            {
                headerBytesRead = await fs.ReadAsync(header, 0, header.Length, ct);
            }

            for (int i = 0; i < headerBytesRead; i++)
            {
                if (header[i] == 0)
                {
                    _logger?.LogWarning($"[TOOL] Binary file rejected: {resolvedPath}", LogSource.AI);
                    return new ToolResult($"Error: Binary file detected. Cannot read '{path}' as text.", IsError: true);
                }
            }

            // External script override (synchronous, kept for backward compatibility)
            if (!string.IsNullOrWhiteSpace(_config.ReadToolScriptPath))
            {
                return new ToolResult(ReadFileViaExternalScript(_config.ReadToolScriptPath, resolvedPath));
            }

            // Read the file content
            var content = await File.ReadAllTextAsync(resolvedPath, ct);
            _logger?.LogInfo($"[TOOL] read_file: {resolvedPath} ({content.Length} chars)", LogSource.AI);
            return new ToolResult(content);
        }
        catch (UnauthorizedAccessException)
        {
            _logger?.LogWarning($"[TOOL] Access denied to file: {path}", LogSource.AI);
            return new ToolResult($"Error: Access denied to file: {path}", IsError: true);
        }
        catch (OperationCanceledException)
        {
            return new ToolResult("Error: File read was cancelled.", IsError: true);
        }
        catch (IOException ex)
        {
            _logger?.LogError($"[TOOL] read_file IO error: {ex.Message}", LogSource.AI);
            return new ToolResult($"Error reading file: {ex.Message}", IsError: true);
        }
        catch (Exception ex)
        {
            _logger?.LogError($"[TOOL] read_file unexpected error: {ex.Message}", LogSource.AI);
            return new ToolResult($"Error: Unexpected error reading file: {ex.Message}", IsError: true);
        }
    }

    private static string ReadFileViaExternalScript(string scriptPath, string filePath)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = scriptPath,
                    Arguments = $"\"{filePath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit(10000);

            return !string.IsNullOrEmpty(error)
                ? $"Error from external script: {error}"
                : output;
        }
        catch (Exception ex)
        {
            return $"Error executing external script '{scriptPath}': {ex.Message}";
        }
    }
}
