# Overseer Agent – Cross‑Provider Tool Orchestration (future version)

## Goal
The **Overseer** agent will coordinate tool chaining across multiple AI providers (e.g., NVIDIA, Anthropic, Gemini) and across sessions. It will:
1. Receive a high‑level request.
2. Choose the most appropriate provider for each step.
3. Invoke tools, collect results, and feed them to the next provider.
4. Enforce a configurable recursion depth (`AppConfig.MaxToolRecursionDepth`).
5. Persist intermediate results for multi‑session workflows.

## Why it matters
- Different models excel at different tasks (search vs. reasoning).
- Chaining lets us keep costs low by using the cheapest model for cheap steps and a larger model only when needed.
- A single orchestrator prevents the UI from showing raw JSON tool calls.

## Design Sketch (v1)
```
OverseerAgent
├─ ProviderSelector   // picks provider based on tool capabilities
├─ ExecutionEngine   // calls the selected provider's ICliProvider.ExecuteAsync
├─ ContextStore       // stores ChatMessage history per session
└─ RecursionGuard    // uses AppConfig.MaxToolRecursionDepth to avoid loops
```

## Defensive programming notes
- All public methods validate arguments (null checks, range checks).
- Depth limit is clamped to 1‑100 in `AppConfig.MaxToolRecursionDepth`.
- Provider selection falls back to a default provider on failure.
- JSON parsing uses try/catch(JsonException) to avoid crashes.
- File‑system tools respect `AllowOutsideProjectRead` and sanitize paths.

## TODO (next major version)
- Add `AppConfig.EnabledProviders` UI and config handling.
- Implement `OverseerAgent` class with the design above.
- Wire the agent into `ChatViewModel` (replace direct NvidiaProvider calls).
- Add unit tests for multi‑provider chaining and recursion‑limit enforcement.
- Extend UI to show Overseer progress.
