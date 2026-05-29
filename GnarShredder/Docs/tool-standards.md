# 🛠️ GnarShredder Tool System — Architecture & Standards

## Overview

The GnarShredder tool system lets the AI assistant read, browse, and search project files through structured tool calls. Each tool is a self-contained class implementing `ITool`, registered in a central `ToolRegistry`, and exposed to the LLM via OpenAI function calling (JSON Schema format).

## Architecture

```
┌──────────────────────────────────────────────────┐
│              ChatViewModel                        │
│  ┌──────────────────────────────────────────────┐│
│  │ DynamicSystemPromptBuilder                   ││
│  │  → queries ToolRegistry for all tools        ││
│  │  → builds prompt: "You have access to..."    ││
│  └──────────────────────┬───────────────────────┘│
│                         │ prompt + tool defs      │
│                         ▼                         │
│  ┌──────────────────────────────────────────────┐│
│  │              NvidiaProvider                   ││
│  │  → sends request with ChatCompletionOptions   ││
│  │  → streams response, collects tool calls      ││
│  │  → delegates to ToolRegistry for execution    ││
│  └──────────────────────┬───────────────────────┘│
│                         │ tool name + args        │
│                         ▼                         │
│  ┌──────────────────────────────────────────────┐│
│  │              ToolRegistry                     ││
│  │  → looks up ITool by name                     ││
│  │  → calls ExecuteAsync(args, context)          ││
│  │  → returns ToolResult                         ││
│  └──┬───────────┬───────────┬───────────────────┘│
│     │           │           │                     │
│  ┌──▼──┐   ┌───▼───┐  ┌───▼───┐                  │
│  │Read │   │Grep   │  │Glob   │  ...              │
│  │File │   │Search │  │Search │                    │
│  └─────┘   └───────┘  └───────┘                   │
└──────────────────────────────────────────────────┘
```

## Core Interface: `ITool`

Every tool implements this contract:

```csharp
public interface ITool
{
    /// <summary>Unique tool name for LLM function calling (e.g. "read_file").</summary>
    string Name { get; }

    /// <summary>LLM-facing description of what this tool does.</summary>
    string Description { get; }

    /// <summary>
    /// JSON Schema describing parameters as BinaryData.
    /// Format: { type: "object", properties: {...}, required: [...] }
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

### Naming Rules
- `Name`: `[a-zA-Z0-9_.-]`, 1-128 characters, no whitespace
- Use `snake_case` for multi-word names (matching LLM function calling convention)
- Examples: `read_file`, `list_directory`, `grep_search`, `find_file`

### Parameter Schema (JSON Schema / OpenAI Function Calling)

All tools use the **OpenAI function calling** parameter format, which is the de-facto standard supported by every major LLM provider (OpenAI, Anthropic, Google Gemini, Groq, Together, NVIDIA NIM):

```json
{
  "type": "object",
  "properties": {
    "path": {
      "type": "string",
      "description": "Path to the file or directory"
    }
  },
  "required": ["path"]
}
```

This is the `InputSchema` property — returned as `BinaryData.FromObjectAsJson(...)`.

## ToolRegistry

The `ToolRegistry` is the central assembly point:

- **Singleton** — one instance per app lifetime
- **Registered at startup** in `App.xaml.cs`
- **All tools registered once** — no runtime addition/removal (that's what MCP is for in v2)
- **Thread-safe reads** — registration completes before any requests arrive

```csharp
public class ToolRegistry
{
    public void Register(ITool tool);                    // throws on duplicate
    public ITool? GetTool(string name);                  // null if unknown
    public IReadOnlyList<ITool> GetAllTools();            // all registered
    public List<ChatTool> GetOpenAITools();               // OpenAI tool definitions
}
```

## ToolContext

Execution context passed to every tool:

```csharp
public record ToolContext(
    Guid SessionId,
    string WorkingDirectory,
    AppConfig Config,
    CancellationToken CancellationToken,
    Action<string>? OnStreamEvent
);
```

## ToolResult

Uniform return envelope:

```csharp
public record ToolResult(
    string Content,
    JsonElement? StructuredData,  // optional JSON for structured results
    bool IsError                  // false = success, true = execution error
);
```

Tool execution errors go in the result (with `IsError: true`) so the LLM can see and self-correct. Infrastructure failures (tool not found, JSON parse error) are handled at the provider level.

## Tool Annotations

Safety hints for LLM orchestration:

```csharp
public record ToolAnnotations(
    bool ReadOnlyHint = true,       // tool only reads, no side effects
    bool DestructiveHint = false,   // tool can modify/delete data
    bool IdempotentHint = false     // calling multiple times is safe
);
```

## Security Model

### Path Traversal Prevention
1. **Check BEFORE normalization**: Raw path is scanned for `..` components **before** `Path.GetFullPath()` resolves them
2. **After normalization**: The resolved path is checked against the project directory prefix
3. **Config-controlled**: `AppConfig.AllowOutsideProjectRead` enables/disables the boundary check

### File Size Limit
- `AppConfig.SearchMaxFileSize` (default: 10MB)
- Checked via `FileInfo.Length` before reading
- Prevents OOM from gigabyte files

### Binary File Detection
- First 8KB scanned for null bytes (0x00)
- Binary files (`.exe`, `.dll`, `.png`, etc.) return a clear error instead of garbled text
- Covers all common binary formats

### Regex ReDoS Protection (GrepSearchTool)
- Each file has a 2-second regex timeout
- Files exceeding the timeout are skipped with a warning in the result

## Available Tools

| Tool | Name | Description | Annotations |
|------|------|-------------|-------------|
| Read File | `read_file` | Read a file from disk | ReadOnly |
| List Directory | `list_directory` | List files and folders | ReadOnly |
| Grep Search | `grep_search` | Regex search file contents | ReadOnly |
| Glob Search | `glob_search` | Find files by name pattern | ReadOnly |
| Find File | `find_file` | Quick file name lookup | ReadOnly |

## Dynamic System Prompt

Instead of a hardcoded string, the `DynamicSystemPromptBuilder` generates the prompt from all registered tools:

```
You have access to the following tools for browsing and searching the project:

- `read_file(path)` — Read a file from disk and return its contents.
- `list_directory(path)` — List files and folders in a directory.
- `grep_search(pattern, path?, filePattern?)` — Search file contents using regex.
- `glob_search(pattern, path?)` — Find files matching a glob pattern.
- `find_file(name, path?)` — Quick file name lookup.

When the user asks about the project structure, start by exploring directories,
then read specific files. Use search tools (grep, glob) to find relevant code.
Always verify file paths exist before reading.

[User's custom system prompt appended here]
```

## Registration Pattern (DI)

Tools are manually registered in `App.xaml.cs`:

```csharp
services.AddSingleton<ToolRegistry>(sp =>
{
    var config = sp.GetRequiredService<AppConfig>();
    var logger = sp.GetRequiredService<ConsoleLogger>();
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
```

## Logging Conventions

Every tool follows this logging pattern:

| Event | Level | Purpose |
|-------|-------|---------|
| Tool registered | `Info` | Startup audit trail |
| Tool not found | `Warning` | LLM requested unknown tool (shouldn't happen normally) |
| Security block | `Warning` | Path traversal or outside-project block |
| File too large | `Warning` | Exceeds `SearchMaxFileSize` |
| Binary file skipped | `Warning` | Null bytes detected |
| Regex timeout | `Warning` | File took >2s for regex (ReDoS protection) |
| Tool execution | `Info` | Success with path + metadata |
| Tool error | `Error` | IOException or unexpected error |

## MCP Support (Planned for v2)

The current architecture is designed to be extended with MCP (Model Context Protocol) support:

1. MCP tools would be wrapped into `ITool` instances by a `McpToolAdapter`
2. The `ToolRegistry` would merge MCP tools with built-in tools
3. Naming convention: `mcp__{serverName}__{toolName}` to avoid collisions
4. See `Docs/mcp-standards.md` for the MCP specification reference

## Document References

- Implementation plan: `plans/tool-system-implementation.md`
- MCP standards: `Docs/mcp-standards.md`
- Chat system standards: `Docs/ChatSystemStandards.md`
- C# best practices: `Docs/BestPracticesCsharp.md`
