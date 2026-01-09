# OpenCode CLI Reference

## Command Structure

### Non-Interactive Mode (Run Command)

**Basic Usage:**
```bash
opencode run [message..]
opencode run Explain how closures work in JavaScript
```

**With Model Selection:**
```bash
opencode run -m provider/model "Your prompt here"
opencode run -m anthropic/claude-3-5-sonnet "Your prompt here"
```

### Model Selection

**Format:** `provider/model`

**Flags:**
- `-m` or `--model` — Select model (format: `provider/model`)

**Discovery:**
```bash
opencode models [provider]  # List models for a provider
opencode models --refresh   # Update cached list
```

### Output Formatting

**Flags:**
- `--format default` — Formatted output (default)
- `--format json` — Raw JSON events for programmatic parsing

**Example:**
```bash
opencode run --format json "Explain async/await"
```

### Run Command Flags

| Flag | Purpose |
|------|---------|
| `--command` | The command to execute |
| `--title` | Session name (uses truncated prompt by default) |
| `--attach` | Connect to running server (avoids cold boot) |
| `--session -s` / `-s` | Continue specific session ID |
| `--continue -c` / `-c` | Resume last session |
| `--share` | Share the session |
| `--file -f` / `-f` | Attach file(s) to message |
| `--format` | Output format (default or json) |

### Global Flags

| Flag | Purpose |
|------|---------|
| `--help` / `-h` | Display help documentation |
| `--log-level` | Control verbosity (DEBUG, INFO, WARN, ERROR) |
| `--print-logs` | Output logs to stderr |

### Headless Server Mode

For better performance with multiple requests:

```bash
# Terminal 1 - Start server
opencode serve

# Terminal 2 - Send requests
opencode run --attach http://localhost:4096 "Your prompt"
```

## Key Differences from Gemini CLI

| Aspect | Gemini CLI | OpenCode CLI |
|--------|-----------|-------------|
| **Command** | Direct execution | `opencode run [prompt]` |
| **Prompt** | Positional arg: `"prompt"` | After `run`: `opencode run "prompt"` |
| **Model** | `--model gemini-2.5-flash` | `-m provider/model` |
| **Output** | `--output-format stream-json` | `--format json` |
| **JSON Events** | Custom format | Standard format (needs testing) |

## Model Format Examples

- `anthropic/claude-3-5-sonnet`
- `anthropic/claude-3-opus`
- `openai/gpt-4o`
- `openai/gpt-4o-mini`
- `google/gemini-2.0-flash`
- `groq/llama-3.3-70b`

## Supported Providers

OpenCode supports 75+ LLM providers including:
- OpenAI
- Anthropic Claude
- Google Gemini
- AWS Bedrock
- Groq
- Azure OpenAI
- OpenRouter
- Local models

## Free/Low-Cost Model Recommendations

Based on common free tiers (as of 2025):
- `google/gemini-2.0-flash` — Google free tier
- `groq/llama-3.3-70b` — Groq free tier (fast inference)
- `groq/mixtral-8x7b` — Groq free tier
- Provider-specific free models vary by API key setup

## JSON Output Format

When using `--format json`, OpenCode outputs JSON events that can be parsed programmatically. The exact format needs to be tested, but should include message content and metadata.

## Notes for Integration

1. OpenCode requires the `run` subcommand for non-interactive execution
2. Model format is `provider/model` (not just model name)
3. Output format flag is `--format` not `--output-format`
4. JSON output structure may differ from Gemini CLI
5. Server mode (`opencode serve` + `--attach`) recommended for performance

## Sources

- [OpenCode CLI Documentation](https://opencode.ai/docs/cli/)
- [OpenCode Models Documentation](https://opencode.ai/docs/models/)
- [OpenCode Commands Documentation](https://opencode.ai/docs/commands/)
- [GitHub - opencode-ai/opencode](https://github.com/opencode-ai/opencode)
