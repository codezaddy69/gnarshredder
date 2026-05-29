# 🌐 Model Context Protocol (MCP) — Reference for Future v2 Support

> **Status**: 📌 Ear-marked for v2. Not implemented in the current tool system.
> This document serves as a reference for when MCP support is added.

---

## Overview

**MCP (Model Context Protocol)** is an open standard developed by Anthropic for connecting LLM applications with external tools, data sources, and services. It provides a unified way for AI tools to discover and invoke capabilities from any MCP-compatible server.

Think of it as **USB-C for AI tools** — one protocol that any LLM app can use to connect to any tool server.

---

## Architecture

```
┌──────────────┐     JSON-RPC 2.0     ┌──────────────┐
│    Host      │ ◄──────────────────► │    Server    │
│  (LLM App)   │                      │ (Tool Provider)│
│  ┌────────┐  │                      │              │
│  │ Client │──┘                      │  tools/list  │
│  └────────┘                         │  tools/call  │
└──────────────┘                      └──────────────┘
```

| Role | Description | GnarShredder Equivalent |
|------|-------------|------------------------|
| **Host** | The LLM application that initiates connections | `ChatViewModel` + `NvidiaProvider` |
| **Client** | In-app connector that speaks MCP | Would be a new `McpClient` service |
| **Server** | External process providing tools | Any MCP-compatible server (e.g., filesystem, database, web search) |

---

## Protocol Messages

### Tool Discovery (`tools/list`)

Request:
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "method": "tools/list",
  "params": {}
}
```

Response:
```json
{
  "jsonrpc": "2.0",
  "id": 1,
  "result": {
    "tools": [
      {
        "name": "get_weather",
        "description": "Get current weather for a location",
        "inputSchema": {
          "type": "object",
          "properties": {
            "location": { "type": "string" }
          },
          "required": ["location"]
        }
      }
    ],
    "nextCursor": null
  }
}
```

### Tool Invocation (`tools/call`)

Request:
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "method": "tools/call",
  "params": {
    "name": "read_file",
    "arguments": {
      "path": "/home/user/project/main.cs"
    }
  }
}
```

Response (success):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "content": [
      { "type": "text", "text": "using System;\n..." }
    ],
    "isError": false
  }
}
```

Response (execution error — LLM-visible):
```json
{
  "jsonrpc": "2.0",
  "id": 2,
  "result": {
    "content": [
      { "type": "text", "text": "Error: File not found" }
    ],
    "isError": true
  }
}
```

---

## Tool Definition Schema

```typescript
interface Tool {
  name: string;              // [a-zA-Z0-9_.-], 1-128 chars
  description?: string;      // LLM-facing purpose
  inputSchema: {             // JSON Schema (OpenAI-compatible)
    type: "object";
    properties?: { [key: string]: object };
    required?: string[];
  };
  outputSchema?: {           // Optional output structure
    type: "object";
    properties?: { [key: string]: object };
  };
  annotations?: {            // Safety hints
    title?: string;
    readOnlyHint?: boolean;
    destructiveHint?: boolean;
    idempotentHint?: boolean;
    openWorldHint?: boolean;
  };
}
```

**Key compatibility note**: MCP's `inputSchema` is **identical in shape** to the OpenAI function calling `parameters` field. This means any MCP tool can be adapted to the GnarShredder `ITool` interface by:
1. Taking the `name` + `description` as-is
2. Passing `inputSchema` through to `BinaryData.FromObjectAsJson()` as the `InputSchema`
3. Wrapping `tools/call` behind `ITool.ExecuteAsync()`

---

## Transport Protocols

MCP supports multiple transports:

| Transport | Use Case | Pros | Cons |
|-----------|----------|------|------|
| **stdio** | Local processes | Simple, secure, no network | Requires process spawning |
| **Streamable HTTP** | Remote servers | Firewall-friendly, modern | More complex setup |
| **SSE** (Server-Sent Events) | Legacy remote | Widely supported | Unidirectional without fallback |
| **WebSocket** | Bidirectional streaming | Real-time | More complex |

For GnarShredder v2:
- Start with **stdio** for local tool servers (simplest integration)
- Add **Streamable HTTP** later for remote tools

---

## Tool Result Format

```typescript
interface CallToolResult {
  content: ContentBlock[];   // Array of content blocks
  isError?: boolean;         // false = success, true = execution error
}

type ContentBlock = 
  | { type: "text"; text: string; }
  | { type: "image"; data: string; mimeType: string; }
  | { type: "audio"; data: string; mimeType: string; }
  | { type: "resource"; resource: Resource; };
```

---

## Integration Plan (v2)

### What changes when MCP is added:

1. **New NuGet package**: `ModelContextProtocol` (Microsoft-maintained .NET SDK)
2. **New service**: `McpClientService` — manages MCP connections, handles `tools/list` + `tools/call`
3. **New adapter**: `McpToolAdapter : ITool` — wraps a remote MCP tool into the local `ITool` interface
4. **ToolRegistry extension**: Merges MCP tools with built-in tools at startup
5. **Config**: MCP servers defined in `AppConfig` as a dictionary of server definitions
6. **Naming**: MCP tools get prefix `mcp__{serverName}__{toolName}` to avoid name collisions

### What stays the same:

- `ITool` interface (unchanged — MCP tools adapt to it)
- `ToolRegistry` (unchanged — just gets more registrations)
- `NvidiaProvider` (unchanged — still just calls `GetOpenAITools()`)
- `DynamicSystemPromptBuilder` (unchanged — auto-includes MCP tools)

### Security considerations:

- MCP servers run as external processes or connect over network
- Each server needs explicit permission (allow/ask/deny per tool)
- GnarShredder controls which MCP servers are configured

---

## References

- [MCP Specification](https://spec.modelcontextprotocol.io/)
- [MCP GitHub](https://github.com/modelcontextprotocol)
- [MCP .NET SDK](https://www.nuget.org/packages/ModelContextProtocol)
- GnarShredder tool system: `Docs/tool-standards.md`
