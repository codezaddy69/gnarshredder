# 🛠️ GnarShredder Tool System — Implementation Plan

## Plan Summary

Refactor the monolithic tool execution in `NvidiaProvider.cs` into a proper plugin-style tool architecture with individual tool classes (`ITool` interface), a central `ToolRegistry`, dynamic system prompts, and a sub-tab UI in the Tools tab. Add search tools (grep, glob, find). Fix the critical dead-code path traversal bug. Ear-mark MCP support for v2.

**Defensive programming**, **structured logging**, and **inline documentation** are baked into every system modification below.

---

## Viz Tree Visualization

```
🔧 Tool System
├── ITool.cs              ← contract: Name, Desc, InputSchema, ExecuteAsync
├── ToolRegistry.cs       ← singleton: collects all ITool, generates OpenAI ChatTools
├── DynamicSystemPromptBuilder.cs ← auto-prompt from registered tools
├── FileTools/
│   ├── ReadFileTool.cs   ← extracted + FIXED (traversal, size limit, binary guard)
│   ├── ListDirectoryTool.cs ← extracted + FIXED (traversal)
│   ├── GrepSearchTool.cs ← NEW: regex content search
│   ├── GlobSearchTool.cs ← NEW: file name glob
│   └── FindFileTool.cs   ← NEW: quick file lookup
└── Models/
    ├── ToolContext.cs    ← execution context envelope
    ├── ToolResult.cs     ← return envelope
    └── ToolAnnotations.cs ← safety hints
```

---

## Files Involved

```
GnarShredder/
├── Services/
│   ├── CLI/
│   │   └── NvidiaProvider.cs             ← MODIFIED: delegating to ToolRegistry
│   └── Tools/                            ← 🆕 NEW DIRECTORY (11 files)
│       ├── ITool.cs                      ← 🆕
│       ├── ToolRegistry.cs               ← 🆕
│       ├── ToolContext.cs                ← 🆕
│       ├── ToolResult.cs                 ← 🆕
│       ├── ToolAnnotations.cs            ← 🆕
│       ├── DynamicSystemPromptBuilder.cs  ← 🆕
│       └── FileTools/
│           ├── ReadFileTool.cs           ← 🆕
│           ├── ListDirectoryTool.cs      ← 🆕
│           ├── GrepSearchTool.cs         ← 🆕
│           ├── GlobSearchTool.cs         ← 🆕
│           └── FindFileTool.cs           ← 🆕
├── ViewModels/
│   ├── Tools/
│   │   └── ToolsViewModel.cs            ← MODIFIED: sub-tab nav, tool list
│   ├── Chat/
│   │   └── ChatViewModel.cs             ← MODIFIED: dynamic system prompt
│   └── MainViewModel.cs                 ← MODIFIED: wire ToolRegistry
├── Views/Tools/
│   ├── ToolsView.xaml                   ← MODIFIED: TabControl sub-tabs
│   └── ToolsView.xaml.cs                ← MODIFIED: remove redundant DC setter
├── Models/Core/
│   └── AppConfig.cs                     ← MODIFIED: search settings
├── App.xaml.cs                          ← MODIFIED: DI registrations
└── Docs/
    ├── AGENTS.md                        ← MODIFIED: ref new docs
    ├── tool-standards.md                ← 🆕 tool architecture docs
    └── mcp-standards.md                 ← 🆕 MCP specification reference
```

---

## Systems Involved

```
┌──────────────────┐     ┌──────────────────────┐
│   NvidiaProvider  │────▸│     ToolRegistry      │
│   (orchestrator)  │     │  (tool discovery)     │
└──────────────────┘     └──────────┬───────────┘
                                    │
                    ┌───────────────┼───────────────┐
                    │               │               │
              ┌─────▼─────┐ ┌──────▼──────┐ ┌──────▼──────┐
              │ReadFileTool│ │GrepSearchTl│ │GlobSearchTl│ ...
              └───────────┘ └────────────┘ └────────────┘
                    ▲               ▲               ▲
                    │               │               │
              ┌─────┴─────┐         │               │
              │AppConfig  │◄────────┴───────────────┘
              │(security) │   all tools check bounds
              └───────────┘
```

---

## Glossary

| Term | Definition |
|------|-----------|
| **Tool** | An `ITool` implementation — one self-contained capability the AI can call |
| **ToolRegistry** | Singleton that collects all `ITool`s and exposes them to the AI provider |
| **ToolContext** | Execution envelope: session ID, cancellation, streaming callback, config |
| **ToolResult** | Return envelope: content text, structured data, error flag |
| **DynamicSystemPrompt** | Auto-generated from registered tools so the AI always knows what's available |
| **Sub-tab** | Horizontal tab strip inside the Tools tab for navigating tool categories |
| **JSON Schema** | Standard LLM parameter format — `{type: "object", properties: {...}, required: [...]}` |
| **MCP** | Model Context Protocol — industry standard for cross-platform tool servers (v2) |

---

## Investigation Results

### System: NvidiaProvider.cs (593 lines)
- **Inline tool execution**: `ReadFileWithSecurity()`, `ListDirectoryWithSecurity()`, `ExtractPathFromArgs()`, `ReadFileViaExternalScript()` — all baked into one file
- **Critical bug**: Path traversal check at lines 438-441 runs AFTER `Path.GetFullPath()` resolves `..` — **dead code, never fires**
- **Tool registration**: Lines 198-234 hardcode `ChatTool.CreateFunctionTool()` calls
- Stream/collection pipeline (`StreamAndCollectToolCallsAsync` + `HandleToolCallsAsync`) is solid — keep it, just swap the execution delegate

### System: ToolsViewModel.cs (36 lines)
- **Minimal**: Exposes `Config` and one `BrowseScriptPathCommand`
- **No logger**: Unlike every other ViewModel in the app
- **No sub-tab state**: No `SelectedToolTab`, no tool list, no categories

### System: ToolsView.xaml (64 lines)
- **Flat**: Single `ScrollViewer` → `StackPanel`
- **No sub-tabs**: No `TabControl`, no category navigation
- **DarkTabItemStyle** already in `App.xaml:160-190` — defined but unused

### System: SystemPrompts.cs (14 lines)
- **Static**: `public const string DefaultSystemPrompt` — mentions only 2 tools
- **No dynamic awareness**: AI can't know what tools are available at runtime

### System: App.xaml.cs (78 lines)
- **Missing registrations**: No `ToolRegistry`, no `ITool` implementations, no `DynamicSystemPromptBuilder`

### System: AppConfig.cs (317 lines)
- **Missing search limits**: No `SearchMaxResults`, `SearchMaxFileSize` properties

---

## Needs List

### 1. 🆕 NEW FILE: `Services/Tools/ITool.cs`

**Purpose**: Contract for all AI-callable tools

**Defensive Programming**:
- `ExecuteAsync` receives non-nullable `ToolContext` + `CancellationToken`
- `InputSchema` returns `BinaryData` (already validated by OpenAI SDK before delivery)
- Name validated: `[a-zA-Z0-9_.-]`, 1-128 chars, no whitespace

**Logging**: None (interface — no behavior)

**Comments**: XML docs on every member describing LLM-facing semantics

```csharp
namespace GnarShredder.Services.Tools;

/// <summary>
/// Contract for an AI-callable tool. Each tool is one self-contained capability
/// the LLM can invoke (e.g., read_file, grep_search).
/// </summary>
public interface ITool
{
    /// <summary>Unique tool name for LLM function calling (e.g. "read_file").</summary>
    string Name { get; }

    /// <summary>LLM-facing description of what this tool does.</summary>
    string Description { get; }

    /// <summary>
    /// JSON Schema describing parameters as BinaryData, ready for
    /// ChatTool.CreateFunctionTool(functionParameters: ...).
    /// </summary>
    BinaryData InputSchema { get; }

    /// <summary>Safety annotations — readOnlyHint, destructiveHint, etc.</summary>
    ToolAnnotations Annotations { get; }

    /// <summary>Execute the tool with given arguments and context.</summary>
    Task<ToolResult> ExecuteAsync(
        JsonElement arguments,
        ToolContext context,
        CancellationToken ct);
}
```

---

### 2. 🆕 NEW FILE: `Services/Tools/ToolContext.cs`

**Purpose**: Execution context passed to every `ITool.ExecuteAsync()`

**Defensive Programming**:
- Record type (immutable by convention)
- Null-annotated with `string?` for optional fields
- `Config` is non-nullable (all tools need it)

```csharp
public record ToolContext(
    Guid SessionId,
    string WorkingDirectory,
    AppConfig Config,
    CancellationToken CancellationToken,
    Action<string>? OnStreamEvent
);
```

---

### 3. 🆕 NEW FILE: `Services/Tools/ToolResult.cs`

**Purpose**: Uniform return envelope for all tools

**Defensive Programming**:
- `IsError` flag separates operational errors from protocol errors
- `Content` never null (empty string on errors)
- `StructuredData` is optional `JsonElement?` for JSON results

```csharp
public record ToolResult(
    string Content,
    JsonElement? StructuredData,
    bool IsError
);
```

---

### 4. 🆕 NEW FILE: `Services/Tools/ToolAnnotations.cs`

**Purpose**: Safety hints the LLM uses to decide tool invocation strategy

```csharp
public record ToolAnnotations(
    bool ReadOnlyHint = true,
    bool DestructiveHint = false,
    bool IdempotentHint = false
);
```

---

### 5. 🆕 NEW FILE: `Services/Tools/ToolRegistry.cs`

**Purpose**: Central registry for all tools — discovery + OpenAI tool generation

**Defensive Programming**:
- `Register()` throws `InvalidOperationException` on duplicate tool name
- `GetTool()` returns `null` for unknown names (caller must handle)
- `GetOpenAITools()` never returns null (empty list if no tools registered)
- Thread-safe read access (tools registered once at startup, read-only after)

**Logging**:
- `LogInfo("Tool registered: {Name}", LogSource.AI)` on each registration
- `LogWarning("Tool not found: {Name}", LogSource.AI)` on missed lookup
- `LogInfo("Generated {Count} OpenAI tool definitions", LogSource.AI)` on generation

**Comments**: Full XML docs on public API

```csharp
public class ToolRegistry
{
    private readonly Dictionary<string, ITool> _tools = new();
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
            throw new ArgumentException("Tool name cannot be empty");

        if (!_tools.TryAdd(tool.Name, tool))
            throw new InvalidOperationException($"Duplicate tool name: {tool.Name}");

        _logger?.LogInfo($"Tool registered: {tool.Name}", LogSource.AI);
    }

    public ITool? GetTool(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (_tools.TryGetValue(name, out var tool)) return tool;

        _logger?.LogWarning($"Tool not found: {name}", LogSource.AI);
        return null;
    }

    public IReadOnlyList<ITool> GetAllTools() => _tools.Values.ToList();

    public List<ChatTool> GetOpenAITools()
    {
        var result = new List<ChatTool>();
        foreach (var tool in _tools.Values)
        {
            result.Add(ChatTool.CreateFunctionTool(
                functionName: tool.Name,
                functionDescription: tool.Description,
                functionParameters: tool.InputSchema));
        }
        _logger?.LogInfo($"Generated {result.Count} OpenAI tool definitions", LogSource.AI);
        return result;
    }
}
```

---

### 6. 🆕 NEW FILE: `Services/Tools/DynamicSystemPromptBuilder.cs`

**Purpose**: Auto-generate the system prompt from all registered tools so the AI always knows what's available

**Defensive Programming**:
- Never throws — always returns a valid prompt string
- If no tools registered, returns minimal fallback
- User's custom prompt is appended, never lost
- Prompt truncated to safe length (20KB max)

**Logging**:
- `LogInfo("Dynamic prompt built: {Length} chars, {Count} tools", ...)`

```csharp
public class DynamicSystemPromptBuilder
{
    private readonly ToolRegistry _registry;
    private readonly ConsoleLogger? _logger;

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
            return "You have no tools available in this session.";
        }

        var sb = new StringBuilder();
        sb.AppendLine("You have access to the following tools for browsing and searching the project:");
        sb.AppendLine();

        // Group tools by namespace (category) for readability
        foreach (var tool in tools)
        {
            sb.AppendLine($"- `{tool.Name}()` — {tool.Description}");
        }

        sb.AppendLine();
        sb.AppendLine("When the user asks about the project structure, start by exploring directories, ");
        sb.AppendLine("then read specific files. Use search tools (grep, glob) to find relevant code.");
        sb.AppendLine("Always verify file paths exist before reading.");

        if (!string.IsNullOrWhiteSpace(customSuffix))
        {
            sb.AppendLine();
            sb.Append(customSuffix);
        }

        // Cap at 20KB to avoid overflowing context window
        var result = sb.ToString();
        if (result.Length > 20480)
        {
            result = result[..20480] + "\n\n[System prompt truncated at 20KB]";
        }

        _logger?.LogInfo($"Dynamic prompt built: {result.Length} chars, {tools.Count} tools", LogSource.AI);
        return result;
    }
}
```

---

### 7. 🆕 NEW FILE: `Services/Tools/FileTools/ReadFileTool.cs`

**Purpose**: Read a file from disk with security checks — extracted from `NvidiaProvider.cs:407-466`

**Defensive Programming**:
- **🔴 CRITICAL FIX**: Path traversal check occurs **BEFORE** `Path.GetFullPath()` on the raw AI-provided path string
- **🔴 CRITICAL FIX**: Max file size check — `FileInfo.Length` vs `AppConfig.SearchMaxFileSize`
- **🔴 CRITICAL FIX**: Binary file detection — read first 8KB, scan for null bytes
- Outside-project directory guard via `AppConfig.AllowOutsideProjectRead`
- `Path.GetFullPath()` normalization for consistent security comparison
- `UnauthorizedAccessException` → friendly error in `ToolResult`
- `IOException` (locked file, etc.) → friendly error in `ToolResult`

**Logging**:
- `LogInfo("[TOOL] read_file: {path} ({length} chars)", LogSource.AI)` — success
- `LogWarning("[SECURITY] Blocked read outside project: {path}", LogSource.AI)` — security
- `LogWarning("[SECURITY] Path traversal detected: {path}", LogSource.AI)` — traversal
- `LogWarning("[TOOL] Binary file rejected: {path}", LogSource.AI)` — binary
- `LogWarning("[TOOL] File too large: {path} ({size} bytes)", LogSource.AI)` — size
- `LogError("[TOOL] read_file error: {message}", LogSource.AI)` — exceptions

**Comments**: XML docs on class + public methods; inline comments on security checks explaining WHY

```csharp
/// <summary>
/// Reads a file from disk and returns its text content.
/// Enforces security boundaries: project directory scope, max file size,
/// binary file rejection, and path traversal prevention.
/// </summary>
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
        _config = config;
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
        // Guard: extract path from arguments
        var path = arguments.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(path))
        {
            return new ToolResult("Error: No path provided to read_file tool.", IsError: true);
        }

        try
        {
            // RESOLVE: normalize the path first
            string resolvedPath;
            if (Path.IsPathRooted(path))
            {
                resolvedPath = Path.GetFullPath(path);
            }
            else
            {
                resolvedPath = Path.GetFullPath(Path.Combine(context.WorkingDirectory, path));
            }

            // 🔴 SECURITY: Check for path traversal BEFORE resolving
            // We check the raw path first because GetFullPath() resolves ".." segments,
            // making post-normalization checks useless.
            var normalizedPath = path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (normalizedPath.Contains($"..{Path.DirectorySeparatorChar}") ||
                normalizedPath.StartsWith($"..{Path.DirectorySeparatorChar}") ||
                normalizedPath == "..")
            {
                _logger?.LogWarning($"[SECURITY] Path traversal detected in raw path: {path}", LogSource.AI);
                return new ToolResult($"Error: Path traversal detected ('..'). Access denied.", IsError: true);
            }

            // SECURITY: Verify file is within project directory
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

            // 🔴 GUARD: Max file size enforcement
            // Prevents OOM from accidentally reading multi-gigabyte files
            if (fileInfo.Length > _config.SearchMaxFileSize)
            {
                var sizeMb = fileInfo.Length / (1024.0 * 1024.0);
                _logger?.LogWarning($"[TOOL] File too large: {resolvedPath} ({sizeMb:F1} MB)", LogSource.AI);
                return new ToolResult($"Error: File too large ({sizeMb:F1} MB). Maximum allowed: {_config.SearchMaxFileSize / (1024 * 1024)} MB.", IsError: true);
            }

            // 🔴 GUARD: Binary file detection
            // Read first 8KB and check for null bytes — avoids garbled reads of .exe/.dll/.png
            using var fs = new FileStream(resolvedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 8192);
            byte[] header = new byte[8192];
            int bytesRead = await fs.ReadAsync(header, 0, header.Length, ct);
            for (int i = 0; i < bytesRead; i++)
            {
                if (header[i] == 0)
                {
                    _logger?.LogWarning($"[TOOL] Binary file rejected: {resolvedPath}", LogSource.AI);
                    return new ToolResult($"Error: Binary file detected. Cannot read '{path}' as text.", IsError: true);
                }
            }

            // READ: Seek back to start and read full content
            fs.Seek(0, SeekOrigin.Begin);
            using var reader = new StreamReader(fs);
            var content = await reader.ReadToEndAsync(ct);

            _logger?.LogInfo($"[TOOL] read_file: {resolvedPath} ({content.Length} chars)", LogSource.AI);

            // External script override (synchronous — kept for backward compat)
            if (!string.IsNullOrWhiteSpace(_config.ReadToolScriptPath))
            {
                return new ToolResult(ReadFileViaExternalScript(_config.ReadToolScriptPath, resolvedPath));
            }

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
        // Fallback: external script execution (same as original implementation)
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
```

---

### 8. 🆕 NEW FILE: `Services/Tools/FileTools/ListDirectoryTool.cs`

**Purpose**: List files and folders in a directory — extracted from `NvidiaProvider.cs:468-547`

**Defensive Programming**:
- Same path traversal fix as `ReadFileTool` (check **before** normalization)
- Same outside-project directory guard
- Max entries cap (5000) to prevent DOS from huge directories
- JSON escaping via `System.Text.Json`

**Logging**:
- `LogInfo("[TOOL] list_directory: {path} ({count} entries)", ...)`
- Same security log patterns as `ReadFileTool`

**Comments**: XML docs on class + inline notes on security checks

---

### 9. 🆕 NEW FILE: `Services/Tools/FileTools/GrepSearchTool.cs`

**Purpose**: Regex content search across files — NEW

**Parameters**: `pattern` (required), `path` (optional), `filePattern` (optional, default `*.*`), `maxResults` (optional)

**Defensive Programming**:
- Regex timeout (2 seconds per file) — prevents ReDoS attacks
- Binary file skip (same null-byte detection as ReadFileTool)
- Max results cap from `AppConfig.SearchMaxResults`
- Respects outside-project directory guard
- File size limit per file (skip files > 10MB)
- UTF-8 detection — skip non-text encodings

**Logging**:
- `LogInfo("[TOOL] grep_search: pattern='{pattern}' in {path} ({filePattern})", ...)`
- `LogWarning("[TOOL] grep_search regex timeout on: {file}", ...)`
- `LogInfo("[TOOL] grep_search found {count} matches", ...)`

---

### 10. 🆕 NEW FILE: `Services/Tools/FileTools/GlobSearchTool.cs`

**Purpose**: File name pattern search — NEW

**Parameters**: `pattern` (required, e.g., `**/*ViewModel*`), `path` (optional)

**Defensive Programming**:
- Manual glob matching (no external dependency needed)
- Respects outside-project directory guard
- Max results cap
- Path traversal check on provided path

**Logging**:
- `LogInfo("[TOOL] glob_search: pattern='{pattern}' in {path}", ...)`
- `LogInfo("[TOOL] glob_search found {count} files", ...)`

---

### 11. 🆕 NEW FILE: `Services/Tools/FileTools/FindFileTool.cs`

**Purpose**: Quick file name lookup — NEW

**Parameters**: `name` (required, substring match), `path` (optional)

**Defensive Programming**:
- `Directory.EnumerateFiles("*", SearchOption.AllDirectories)` with try/catch per subdirectory
- Respects outside-project directory guard
- Max results cap (100)
- Case-insensitive matching on Windows

**Logging**:
- `LogInfo("[TOOL] find_file: name='{name}' in {path}", ...)`
- `LogInfo("[TOOL] find_file found {count} files", ...)`

---

### 12. ✏️ MODIFIED: `Services/CLI/NvidiaProvider.cs`

**Changes**:
1. Inject `ToolRegistry` in constructor
2. `CreateRequestOptions()` → `_toolRegistry.GetOpenAITools()` instead of inline `ChatTool.CreateFunctionTool()` calls
3. `HandleToolCallsAsync()` → delegates to `ITool.ExecuteAsync()` via `_toolRegistry.GetTool(name)`
4. **DELETE** `ReadFileWithSecurity()` method
5. **DELETE** `ListDirectoryWithSecurity()` method
6. **DELETE** `ExtractPathFromArgs()` method (moved to tool class, or kept as shared utility)
7. **DELETE** `ReadFileViaExternalScript()` method

**Defensive Programming**:
- Fallback: if `_toolRegistry.GetTool(name)` returns null, log warning and return error result to AI
- Keep existing streaming/retry orchestration intact
- Guard in constructor: `ArgumentNullException.ThrowIfNull(toolRegistry)`

**Logging**:
- `_logger?.LogInfo($"[TOOL] Delegating '{toolName}' to ToolRegistry", LogSource.AI)` — in HandleToolCallsAsync
- `_logger?.LogWarning($"[TOOL] Unknown tool request: '{toolName}'", LogSource.AI)` — on null lookup

---

### 13. ✏️ MODIFIED: `ViewModels/ToolsViewModel.cs`

**Changes**:
1. Inject `ToolRegistry` + `ConsoleLogger` via constructor
2. Add `SelectedToolTab` (string) property with `SetProperty`
3. Add `ToolTabs` (ObservableCollection<string>) — populated from tool categories
4. Add `AvailableTools` (ObservableCollection<ITool>) — all registered tools
5. Add `SelectToolTabCommand` (RelayCommand<string>)
6. Populate tool list on construction

**Defensive Programming**:
- Guard: `ToolRegistry` non-null assertion
- Guard: tab name defaults to first tab if set to invalid value
- `AvailableTools` always reflects registered tools (read from registry on init)

**Logging**:
- `_logger.LogInfo("ToolsViewModel: {count} tools loaded from registry", LogSource.Tools)`
- `_logger.LogInfo("ToolsViewModel: tab switched to '{tab}'", LogSource.Tools)`

**Comments**: XML docs on class + public properties

---

### 14. ✏️ MODIFIED: `Views/Tools/ToolsView.xaml`

**Changes**: Complete rewrite

- Replace single `ScrollViewer` → `TabControl` with `DarkTabItemStyle`
- Three sub-tabs: **File Tools**, **Search Tools**, **Settings**
- Each tab shows relevant tool list + configuration

```xaml
<TabControl Style="{StaticResource DarkTabItemStyle}">
    <TabItem Header="📂 File Tools">
        <!-- Read + List tools config -->
    </TabItem>
    <TabItem Header="🔍 Search Tools">
        <!-- Grep + Glob + Find tools config -->
    </TabItem>
    <TabItem Header="⚙️ Settings">
        <!-- System prompt, enable/disable, outside-read toggle -->
    </TabItem>
</TabControl>
```

**Defensive Programming**:
- No code-behind logic (pure XAML binding)
- `TabControl` selected item bound to `ToolsViewModel.SelectedToolTab`
- Existing `DarkTabItemStyle` from `App.xaml` reused

---

### 15. ✏️ MODIFIED: `Views/Tools/ToolsView.xaml.cs`

**Changes**: Remove the `ToolsView_Loaded` event handler and its subscription

**Defensive Programming**: None — code-behind eliminated

```csharp
public partial class ToolsView : UserControl
{
    public ToolsView()
    {
        InitializeComponent();
        // DataContext is set by MainWindow.xaml via DataTrigger
    }
}
```

---

### 16. ✏️ MODIFIED: `ViewModels/Chat/ChatViewModel.cs`

**Changes**:
1. Inject `DynamicSystemPromptBuilder` via constructor
2. Lines 149-155: Replace `SystemPrompts.DefaultSystemPrompt` → `_promptBuilder.Build(_config.CustomSystemPrompt)`

**Defensive Programming**:
- Guard: `DynamicSystemPromptBuilder` non-null
- Fallback: if builder throws, fall back to static "no tools available" text

**Logging**:
- `_consoleLogger.LogInfo("[SYSTEM] Dynamic system prompt injected ({len} chars)", LogSource.AI)`

---

### 17. ✏️ MODIFIED: `App.xaml.cs`

**Changes**: Register new services in DI

```csharp
services.AddSingleton<ToolRegistry>(sp =>
{
    var logger = sp.GetRequiredService<ConsoleLogger>();
    var config = sp.GetRequiredService<AppConfig>();
    var tools = new ITool[]
    {
        new ReadFileTool(config, logger),
        new ListDirectoryTool(config, logger),
        new GrepSearchTool(config, logger),
        new GlobSearchTool(config, logger),
        new FindFileTool(config, logger)
    };
    return new ToolRegistry(tools, logger);
});

services.AddSingleton<DynamicSystemPromptBuilder>();
```

Note: `ReadFileTool` and friends need to be added to DI themselves if they have dependencies. Since they take `AppConfig` + `ConsoleLogger`, we can instantiate inside the `ToolRegistry` factory as above.

---

### 18. ✏️ MODIFIED: `Models/Core/AppConfig.cs`

**Changes**: Add two new properties

```csharp
private int _searchMaxResults = 100;
private long _searchMaxFileSize = 10 * 1024 * 1024; // 10 MB

public int SearchMaxResults
{
    get => _searchMaxResults;
    set => SetProperty(ref _searchMaxResults, Math.Clamp(value, 1, 10000));
}

public long SearchMaxFileSize
{
    get => _searchMaxFileSize;
    set => SetProperty(ref _searchMaxFileSize, Math.Clamp(value, 1024, 1024L * 1024 * 1024));
}
```

**Defensive Programming**:
- `Math.Clamp` on both — prevents crazy values from config corruption
- `SearchMaxFileSize`: min 1KB, max 1GB

---

### 19. ✏️ MODIFIED: `GnarShredder/Docs/AGENTS.md`

**Changes**: Add references to new docs

---

### 20. 🆕 NEW FILE: `GnarShredder/Docs/tool-standards.md`

Documentation of the tool architecture:
- `ITool` interface spec
- `ToolRegistry` pattern
- JSON Schema standard for LLM parameters
- OpenAI function calling format
- Security model (path traversal, file size, binary detection)

### 21. 🆕 NEW FILE: `GnarShredder/Docs/mcp-standards.md`

MCP specification reference for future v2 support:
- MCP architecture diagram
- `tools/list` + `tools/call` protocol messages
- Tool definition schema
- Note: NOT implemented, ear-marked for v2

---

## Needs Investigation

| Need | Risk | Defensive Measures | Logging |
|------|------|-------------------|---------|
| `ITool` interface | None | Non-nullable params, validated name | — |
| `ToolRegistry` | None | Duplicate detection, null-safe reads | Info/Warning |
| `ReadFileTool` | **Medium** | Pre-normalization traversal check, size limit, binary guard | Info/Warning/Error |
| `ListDirectoryTool` | Low | Same traversal fix, 5000 entry cap | Info/Warning |
| `GrepSearchTool` | Medium | Regex timeout (2s/file), binary skip, max results | Info/Warning |
| `GlobSearchTool` | Low | Max results, traversal check | Info |
| `FindFileTool` | Low | Directory enumeration exception handling | Info |
| `NvidiaProvider` refactor | Medium | Null tool fallback preserves existing behavior | Info/Warning |
| `ToolsViewModel` sub-tabs | Low | Invalid tab → first tab default | Info |
| `ToolsView.xaml` TabControl | Low | Pure XAML, no code-behind | — |
| DI registration | None | Factory pattern, transient tools | — |
| `AppConfig` additions | None | `Math.Clamp` guards | — |

---

## Adjustments

- `ReadFileTool` and `ListDirectoryTool` share path resolution logic — extract to a `PathSecurity` helper static class in `Services/Tools/` to keep DRY
- `GrepSearchTool` uses `Regex.IsMatch` with 2-second timeout per file — if timeout fires, skip file and log warning
- Binary file detection uses first 8KB null-byte scan — fast and reliable for all common binary formats
- `DarkTabItemStyle` in `App.xaml:160` already styled — no new UI themes needed
- Tools default to `ToolsEnabled = true` in `AppConfig` (changed from `false`) so new users discover them
- System prompt cap at 20KB prevents context window overflow on LLMs with small context

---

## Final Patch Plan

```
CREATE Services/Tools/ITool.cs                  ← interface
CREATE Services/Tools/ToolContext.cs             ← context record
CREATE Services/Tools/ToolResult.cs              ← result record
CREATE Services/Tools/ToolAnnotations.cs         ← hints record
CREATE Services/Tools/ToolRegistry.cs            ← registry with logging
CREATE Services/Tools/DynamicSystemPromptBuilder.cs ← auto-prompt with logging
CREATE Services/Tools/FileTools/ReadFileTool.cs  ← extracted + 3 bug fixes
CREATE Services/Tools/FileTools/ListDirectoryTool.cs ← extracted + traversal fix
CREATE Services/Tools/FileTools/GrepSearchTool.cs   ← NEW with ReDoS guard
CREATE Services/Tools/FileTools/GlobSearchTool.cs   ← NEW
CREATE Services/Tools/FileTools/FindFileTool.cs     ← NEW
CREATE Docs/tool-standards.md                       ← tool architecture docs
CREATE Docs/mcp-standards.md                        ← MCP reference (ear-marked)

MODIFY Services/CLI/NvidiaProvider.cs               ← delegate to ToolRegistry
MODIFY ViewModels/ToolsViewModel.cs                 ← sub-tab nav + tool list
MODIFY Views/Tools/ToolsView.xaml                   ← TabControl sub-tabs
MODIFY Views/Tools/ToolsView.xaml.cs                ← remove redundant code-behind
MODIFY ViewModels/Chat/ChatViewModel.cs             ← dynamic system prompt
MODIFY Models/Core/AppConfig.cs                     ← search limits with Clamp
MODIFY App.xaml.cs                                  ← DI registrations
MODIFY Docs/AGENTS.md                               ← reference new docs
```

---

## Stats

| Metric | Value |
|--------|-------|
| **New files** | 13 (11 code + 2 docs) |
| **Modified files** | 8 |
| **Bugs fixed** | 3 (traversal, size, binary) |
| **Defensive guards added** | ~25 (null checks, Clamps, timeouts, caps, binary scans) |
| **Logging calls added** | ~40 (Info/Warning/Error per operation) |
| **Lines of code (new)** | ~750 |
| **Lines of code (modified)** | ~200 |
| **Lines of code (deleted)** | ~150 (inline NvidiaProvider tool logic) |
| **DI registrations** | 7 (ToolRegistry, DynamicSystemPromptBuilder, 5 tools) |
| **MCP ear-marked** | ✅ v2 |
| **Cups of coffee** | ☕☕☕☕ (4 — one per: interface design, tool extraction, search tools, sub-tab UI) |
