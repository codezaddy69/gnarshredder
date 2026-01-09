# OpenCode CLI Tool Events Documentation

## Overview
OpenCode CLI uses a different JSON event format than Gemini CLI for tool calls. This document describes the structure based on observed output.

## Tool Event Types

### tool_use Event
Triggered when a tool is executed.

**Structure:**
```json
{
  "type": "tool_use",
  "timestamp": 1767589306659,
  "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
  "part": {
    "id": "prt_b8c8860f7001OMS4xG7YuLlIYo",
    "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
    "messageID": "msg_b8c8855c4001v8swr9cU3VcXUQ",
    "type": "tool",
    "callID": "call_5eb047366018426aab9e3557",
    "tool": "list",
    "state": {
      "status": "completed",
      "input": {
        "path": "C:\\Users\\rogue\\Code\\gnarshredder\\GnarShredder"
      },
      "output": "C:\\Users\\rogue\\Code\\gnarshredder\\GnarShredder/\n  Docs/\n    refs/\n      ...",
      "title": "GnarShredder",
      "metadata": {
        "count": 80,
        "truncated": false
      },
      "time": {
        "start": 1767589306626,
        "end": 1767589306657
      }
    }
  }
}
```

**Key Properties:**
- `part.tool`: Tool name (e.g., "list")
- `part.state.input`: Tool parameters as JSON object
- `part.callID`: Unique tool call ID
- `part.state.status`: Completion status ("completed")
- `part.state.output`: Tool execution result

### step_start Event
Indicates the start of an AI reasoning/processing step.

**Structure:**
```json
{
  "type": "step_start",
  "timestamp": 1767589306311,
  "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
  "part": {
    "id": "prt_b8c885fc2001X8oL6b7tQ2Qw1u",
    "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
    "messageID": "msg_b8c8855c4001v8swr9cU3VcXUQ",
    "type": "step-start",
    "snapshot": "4999747861c41c4439d553b5c05f7a66015a62ee"
  }
}
```

### step_finish Event
Indicates the completion of an AI reasoning/processing step.

**Structure:**
```json
{
  "type": "step_finish",
  "timestamp": 1767589306867,
  "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
  "part": {
    "id": "prt_b8c88619d001881xbFbRjABKYL",
    "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
    "messageID": "msg_b8c8855c4001v8swr9cU3VcXUQ",
    "type": "step-finish",
    "reason": "tool-calls",
    "snapshot": "4999747861c41c4439d553b5c05f7a66015a62ee",
    "cost": 0,
    "tokens": {
      "input": 11994,
      "output": 36,
      "reasoning": 0,
      "cache": {
        "read": 597,
        "write": 0
      }
    }
  }
}
```

### text Event
Contains AI-generated text responses.

**Structure:**
```json
{
  "type": "text",
  "timestamp": 1767589310281,
  "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
  "part": {
    "id": "prt_b8c8868a9001SASbZvScygctH0",
    "sessionID": "ses_47377aa8affeHHJv35v6TOrURd",
    "messageID": "msg_b8c886282001ctmwgfNSJuzH03",
    "type": "text",
    "text": "\nFiles in current directory:\n\n**Main Files:**\n- App.xaml, App.xaml.cs\n...",
    "time": {
      "start": 1767589310279,
      "end": 1767589310279
    }
  }
}
```

## Parsing Logic

### Detection
OpenCode events can be identified by the presence of a `part` object at the root level.

### Tool Call Extraction
For `tool_use` events:
- **Tool Name:** `part.tool`
- **Parameters:** `part.state.input` (JSON object)
- **Call ID:** `part.callID`
- **Status:** `part.state.status`
- **Output:** `part.state.output`

### CLI Command Format
```
opencode run "prompt" --format json --model provider/model
```

### Available Models
- opencode/big-pickle (free)
- opencode/glm-4.7-free (free)
- opencode/gpt-5-nano (free)
- opencode/grok-code
- opencode/minimax-m2.1-free (free)
- google/gemini-* (various versions)

## Integration Notes
- OpenCode uses streaming JSON events similar to Gemini
- Tool calls are embedded in the `part` object structure
- Session management uses `sessionID` field
- Cost and token tracking included in step_finish events</content>
<parameter name="filePath">Docs/refs/opencode_cli_documentation.md