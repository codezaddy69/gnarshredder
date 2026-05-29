# 🛠️ Tool System Completion & CodeBox Feature

## Plan Summary

Wire tool call events from the AI provider all the way to the chat UI so users
can **see** what tools are being invoked, inspect arguments, and view results
inline. Along the way: per-tool toggles, a reusable CodeBox control for file
snippets, max-recursion guard, history fix, dead code cleanup, and a sprinkle
of defensive love.

---

## Viz Tree

```
🔧 Tool System Completion
├── 💬 Chat Integration
│   ├── NvidiaProvider emits EVENT:tool_use / EVENT:tool_result
│   ├── ChatViewModel handles both events → creates/updates tool messages
│   └── History filter fixed to preserve tool call messages
├── 🧩 CodeBox Control
│   ├── Views/Shared/CodeBox.xaml + CodeBox.xaml.cs
│   ├── Shows file path header + up to N lines of content
│   └── Inlined in ChatView.xaml for tool result rendering
├── ⚙️ Per-Tool Enable/Disable
│   ├── AppConfig: EnableGrepSearch, EnableGlobSearch, EnableFindFile
│   ├── ToolRegistry.GetOpenAITools() filters by config
│   └── ToolsView.xaml → 3 checkboxes in Search Tools tab
├── 🧼 Cleanup
│   ├── Max recursion depth guard in HandleToolCallsAsync
│   ├── SessionId wired to ToolContext (no more Guid.Empty)
│   └── SystemPrompts.cs deleted (dead code since DynamicSystemPromptBuilder)
```

## Files Involved

```
📁 GnarShredder/
├── Services/
│   ├── CLI/
│   │   └── NvidiaProvider.cs           ← MODIFY (events, depth, session)
│   └── Tools/
│       ├── ToolRegistry.cs              ← MODIFY (filtered GetOpenAITools)
│       └── SystemPrompts.cs             ← DELETE (dead code)
├── Models/
│   └── Core/
│       ├── AppConfig.cs                 ← MODIFY (3 new bool props)
│       └── ChatMessage.cs              ← MODIFY (ToolFilePath computed)
├── ViewModels/
│   └── Chat/
│       └── ChatViewModel.cs            ← MODIFY (history filter, tool_result)
├── Views/
│   ├── Chat/
│   │   └── ChatView.xaml               ← MODIFY (tool call template)
│   ├── Tools/
│   │   └── ToolsView.xaml              ← MODIFY (per-tool checkboxes)
│   └── Shared/                          ← CREATE directory
│       └── CodeBox.xaml                 ← CREATE
│       └── CodeBox.xaml.cs             ← CREATE
```

## Systems Involved

```
🔌 AI Provider (NvidiaProvider)
  └── Emits tool call events → onStreamEvent
📡 Event Router (ChatViewModel.ProcessStreamEvent)
  └── Routes EVENT:tool_use → ProcessEvent → tool_use case
  └── Routes EVENT:tool_result → ProcessEvent → tool_result case
💬 Chat UI (ChatView.xaml DataTemplate)
  └── IsToolCall trigger → inline CodeBox + tool info
🧩 Reusable Control (CodeBox)
  └── DependencyProperties: FilePath, Content, MaxLines
⚙️ Config (AppConfig)
  └── 3 new bool properties for per-tool enable/disable
```

---

## Glossary

| Term | Definition |
|------|-----------|
| `EVENT:tool_use` | Streaming event from provider: "a tool was called" |
| `EVENT:tool_result` | Streaming event from provider: "tool execution finished" |
| `_pendingToolCalls` | Dictionary in ChatViewModel tracking in-flight tool calls |
| `CodeBox` | New UserControl showing file snippet in a styled box |
| `ToolFilePath` | Computed property on ChatMessage parsing `path` from ToolArguments JSON |
| `MaxToolCallDepth` | Hard guard of 10 nested tool calls, throw if exceeded |

---

## Investigation Results

### What Works Today ✅

- Tools are registered, categorized, and displayed in ToolsView tabs
- NvidiaProvider streams text, detects tool calls, executes them, sends follow-up
- Tool definitions (`ChatTool`) are correctly attached to API requests
- `ChatMessage` model has all the properties for tool tracking (`IsToolCall`,
  `ToolName`, `ToolArguments`, `ToolCallId`, `ToolResult`, `ToolCompletedAt`)
- `ChatViewModel.ProcessEvent` already has a `tool_use` handler that creates tool
  call messages
- `ChatView.xaml` DataTemplate already has an `IsToolCall` trigger (transparent bg)

### What's Broken 🔴

| # | Problem | Root Cause | Fix |
|---|---------|-----------|-----|
| 1 | Tool calls invisible in chat | NvidiaProvider never emits tool events via `onStreamEvent` | Add `EVENT:tool_use` and `EVENT:tool_result` emissions |
| 2 | `tool_result` handler is a no-op | `ProcessEvent` case `tool_result` only logs, doesn't update the message | Find matching `_pendingToolCalls` entry, set `ToolResult` + `ToolCompletedAt` |
| 3 | History filter drops tool messages | `ChatMessages.Where(...)` requires `!string.IsNullOrWhiteSpace(Content)` | Add `|| m.IsToolCall` to the filter |
| 4 | History reconstruction in provider also drops them | `BuildMessageList` line 167 checks `!msg.IsToolCall` but tool messages have Role "System" not "Assistant" | Already partially works — see Needs Investigation |
| 5 | Tool execution UI blind | No CodeBox, no result display, no per-tool status | New CodeBox control + chat template section |

### What's Missing 🟡

| # | Gap | Severity |
|---|-----|----------|
| 6 | `SessionId = Guid.Empty` in ToolContext | Low — fix by using config/generated ID |
| 7 | No max recursion guard on nested tool calls | Medium — add `depth` param, throw > 10 |
| 8 | No per-tool enable/disable UI | Medium — 3 new checkboxen |
| 9 | `SystemPrompts.cs` is 100% dead | Low — delete file |

---

## Needs List

### 1. NvidiaProvider.cs — Emit tool call events

**Problem**: `StreamAndCollectToolCallsAsync` and `HandleToolCallsAsync` call
`onStreamEvent` only for text chunks. Tool calls + results are invisible.

**Changes**:

- **`StreamAndCollectToolCallsAsync`** (line ~226-269):
  - After the `await foreach` loop breaks (or finishes), when
    `pendingToolCalls.Count > 0`, iterate each `PendingToolCall` and call:
    ```csharp
    onStreamEvent?.Invoke($"EVENT:tool_use|{tc.Name}|{tc.ArgumentsBuilder}|{tc.ToolCallId}");
    ```

- **`HandleToolCallsAsync`** (line ~343-380):
  - After executing each tool call (line ~310-321), emit:
    ```csharp
    onStreamEvent?.Invoke($"EVENT:tool_result|{tc.Name}|{tc.ToolCallId}|{result}");
    ```
  - **Add `int depth = 0` parameter** to method signature (line 272)
  - At top of method: `if (depth > 10) throw new InvalidOperationException("Max tool call recursion depth (10) exceeded.");`
  - On recursive call (line 376): pass `depth + 1`
  - **`ToolContext` creation** (line ~317): Replace `Guid.Empty` with
    `Guid.TryParse(_config.SessionId, out var sid) ? sid : Guid.NewGuid()`

- **`HandleToolCallsAsync` follow-up loop** (line ~344): wrap in try/catch
  (already done from earlier defensive pass — verify it's there)

### 2. ChatViewModel.cs — Handle tool_result + fix history

**Changes**:

- **`SendMessage` history filter** (lines ~148-150):
  ```csharp
  // BEFORE:
  .Where(m => !m.IsStreaming && !m.IsError && !string.IsNullOrWhiteSpace(m.Content))
  // AFTER:
  .Where(m => !m.IsStreaming && !m.IsError && (!string.IsNullOrWhiteSpace(m.Content) || m.IsToolCall))
  ```

- **`ProcessEvent` case `"tool_result"`** (lines ~435-438):
  ```csharp
  // BEFORE (no-op):
  case "tool_result":
      _consoleLogger.LogInfo($"[EVENT] Tool completed: {eventData}", LogSource.Chat);
      break;

  // AFTER:
  case "tool_result":
      var resultParts = eventData.Split('|', 3); // name | id | result
      if (resultParts.Length >= 3)
      {
          var toolId = resultParts[1];
          var toolResult = resultParts[2];
          if (_pendingToolCalls.TryGetValue(toolId, out var pendingMsg))
          {
              pendingMsg.ToolResult = toolResult;
              pendingMsg.ToolCompletedAt = DateTime.UtcNow;
              _pendingToolCalls.Remove(toolId);
              _consoleLogger.LogInfo($"[EVENT] Tool result stored for '{resultParts[0]}' ({toolId})", LogSource.Chat);
          }
      }
      break;
  ```

### 3. AppConfig.cs — 3 new bool properties

Add after line ~108 (`ShowFreeModelsOnly`):

```csharp
private bool _enableGrepSearch = true;
private bool _enableGlobSearch = true;
private bool _enableFindFile = true;

public bool EnableGrepSearch
{
    get => _enableGrepSearch;
    set { if (_enableGrepSearch != value) { _enableGrepSearch = value; OnPropertyChanged(); } }
}
public bool EnableGlobSearch
{
    get => _enableGlobSearch;
    set { if (_enableGlobSearch != value) { _enableGlobSearch = value; OnPropertyChanged(); } }
}
public bool EnableFindFile
{
    get => _enableFindFile;
    set { if (_enableFindFile != value) { _enableFindFile = value; OnPropertyChanged(); } }
}
```

### 4. ChatMessage.cs — ToolFilePath computed property

Add after `ToolCompletedAt` (line ~30s):

```csharp
public string? ToolFilePath
{
    get
    {
        if (string.IsNullOrWhiteSpace(ToolArguments)) return null;
        try
        {
            using var doc = JsonDocument.Parse(ToolArguments);
            return doc.RootElement.TryGetProperty("path", out var p) ? p.GetString() : null;
        }
        catch
        {
            return null;
        }
    }
}
```

Add `using System.Text.Json;` if not already present at top of file.

### 5. ToolRegistry.cs — Filtered GetOpenAITools

**Change signature**: `GetOpenAITools()` → `GetOpenAITools(AppConfig config)`

**Implementation**:
```csharp
public List<ChatTool> GetOpenAITools(AppConfig config)
{
    return _tools.Values
        .Where(t => t.Name switch
        {
            "grep_search" => config.EnableGrepSearch,
            "glob_search" => config.EnableGlobSearch,
            "find_file" => config.EnableFindFile,
            _ => true
        })
        .Select(t => ChatTool.CreateFunctionTool(t.Name, t.Description, t.InputSchema))
        .ToList();
}
```

### 6. NvidiaProvider.cs — Update GetOpenAITools call

In `CreateRequestOptions` (line ~204-210):
```csharp
// BEFORE:
var tools = _toolRegistry.GetOpenAITools();
// AFTER:
var tools = _toolRegistry.GetOpenAITools(_config);
```

### 7. Views/Shared/CodeBox.xaml + CodeBox.xaml.cs (NEW)

**Class**: `GnarShredder.Views.Shared.CodeBox` (UserControl)

**Dependency Properties**:
- `public string FilePath` — shown in header bar
- `public string Content` — the text to display
- `public int MaxLines` — default 10, max lines before "Show more"

**Template** (CodeBox.xaml):
- Root: `Border` with `SecondaryBrush` background, `8` corner radius, `12` padding
- Inner: `StackPanel`
  - **Header**: `Border` with darker bg + `TextBlock` showing `FilePath` in monospace, semi-bold
  - **Content area**: `ScrollViewer` with `TextBox` (read-only, monospace, dark bg) showing up to `MaxLines` via a converter or MaxLines binding
  - **Expand button**: `Button` "Show more…" visible when content exceeds `MaxLines` (optional — stretch goal)

**Code-behind** (CodeBox.xaml.cs):
- Standard DP boilerplate with `DependencyProperty.Register`
- `FileLineCount` computed property or converter for MaxLines enforcement
- Simpler approach: bind `MaxLines` to TextBox's `MaxLines` property directly

**Simplification**: Since WPF TextBox already supports `MaxLines`, set it directly:
```xml
<TextBox Text="{Binding Content, RelativeSource={RelativeSource AncestorType=UserControl}}"
         MaxLines="{Binding MaxLines, RelativeSource={RelativeSource AncestorType=UserControl}}"
         ... />
```

### 8. ChatView.xaml — Tool call rendering section

**Add namespace** at top:
```xml
xmlns:shared="clr-namespace:GnarShredder.Views.Shared"
```

**In DataTemplate**, after the SystemExpander and ThinkingExpander sections, add:

```xml
<!-- Tool call message -->
<Border Visibility="{Binding IsToolCall, Converter={StaticResource BoolToVisibilityConverter}}"
        Background="{StaticResource SecondaryBrush}"
        CornerRadius="8"
        Padding="12"
        Margin="0,4">
    <StackPanel>
        <TextBlock Text="{Binding ToolName, StringFormat='🔧 {0}'}"
                   FontWeight="Bold" FontSize="13"
                   Foreground="{StaticResource AccentBrush}" />
        <TextBlock Text="{Binding ToolArguments}"
                   FontSize="11"
                   Foreground="{StaticResource TextDimBrush}"
                   FontFamily="Consolas"
                   Margin="0,2,0,0" />
        <shared:CodeBox Content="{Binding ToolResult}"
                         FilePath="{Binding ToolFilePath}"
                         MaxLines="10"
                         Margin="0,8,0,0"
                         Visibility="{Binding ToolResult, Converter={StaticResource StringToVisibilityConverter}}" />
    </StackPanel>
</Border>
```

**Add DataTemplate trigger** to hide the old expander/textbox for tool calls:
```xml
<DataTrigger Binding="{Binding IsToolCall}" Value="True">
    <Setter TargetName="SystemExpander" Property="Visibility" Value="Collapsed" />
    <Setter TargetName="ThinkingExpander" Property="Visibility" Value="Collapsed" />
    <Setter TargetName="MessageTextBox" Property="Visibility" Value="Collapsed" />
</DataTrigger>
```

### 9. ToolsViewModel.cs — Per-tool enable wiring

No changes needed at ViewModel level — we bind directly to `Config.EnableGrepSearch`
etc. from XAML. The ViewModel already exposes `Config`.

### 10. ToolsView.xaml — Per-tool checkboxes in Search tab

In the Search Tools tab, after the search limits border, add:

```xml
<TextBlock Text="Enabled Tools"
           Style="{StaticResource BaseTextStyle}"
           FontWeight="SemiBold" FontSize="14"
           Foreground="{StaticResource AccentBrush}"
           Margin="0,15,0,8" />
<CheckBox Content="Enable Grep Search"
          IsChecked="{Binding Config.EnableGrepSearch}"
          Foreground="{StaticResource TextBrush}"
          Margin="0,0,0,5" />
<CheckBox Content="Enable Glob Search"
          IsChecked="{Binding Config.EnableGlobSearch}"
          Foreground="{StaticResource TextBrush}"
          Margin="0,0,0,5" />
<CheckBox Content="Enable Find File"
          IsChecked="{Binding Config.EnableFindFile}"
          Foreground="{StaticResource TextBrush}" />
```

### 11. SystemPrompts.cs — DELETE

Remove the file `Services/Tools/SystemPrompts.cs`. It is 100% dead — never
imported, referenced, or constructed anywhere.

---

## Needs Investigation

### Investigation 1: NvidiaProvider.BuildMessageList — tool call history reconstruction

**Finding**: The history reconstruction in `BuildMessageList` (lines 155-195)
already handles tool calls. The `switch` on `msg.Role` has cases for
`"Assistant" when msg.IsToolCall` and creates `AssistantChatMessage` with
`ChatToolCall` list. This looks correct as long as:
1. The tool call messages are included in `history` (passed from ChatViewModel)
2. The messages have correct `Role`, `ToolCallId`, `ToolName`, `ToolArguments`

**Verdict**: The main fix is in ChatViewModel (step 2 above) — ensuring tool
messages survive the `.Where()` filter. The provider side already works.

### Investigation 2: ChatViewModel.ProcessEvent tool_result — does _pendingToolCalls get populated?

**Finding**: `_pendingToolCalls` is populated by `RegisterToolCall(toolCallId,
message)` which is called from `ProcessToolCall` (the `"⚙️ Tool:"` handler). But
with the new EVENT flow, `ProcessEvent` case `"tool_use"` creates the message
but **does not call** `RegisterToolCall`. So `_pendingToolCalls` will be empty
when `tool_result` arrives via the EVENT flow.

**Fix in `ProcessEvent` case `"tool_use"`** (lines 415-433): After creating the
`eventMessage` and adding to `ChatMessages`, call:
```csharp
RegisterToolCall(toolId, eventMessage);
```

This ensures the `_pendingToolCalls` dictionary is populated, so the
`tool_result` handler can look it up.

### Investigation 3: CodeBox in ChatView — namespace and discovered types

**Finding**: MainWindow.xaml imports view namespaces like this:
```xml
xmlns:chat="clr-namespace:GnarShredder.Views.Chat"
```

ChatView.xaml is a standalone UserControl (loaded as ContentControl content in
MainWindow). It does NOT need to import its own namespace — it's the default.
But for the CodeBox (in `GnarShredder.Views.Shared`), ChatView.xaml needs:
```xml
xmlns:shared="clr-namespace:GnarShredder.Views.Shared"
```

**Verdict**: Add the namespace import. Also create the `Views/Shared/` directory
since it doesn't exist yet.

### Investigation 4: Are there existing converters that can help?

**Finding**: The app has these converters in App.xaml/Resources/Styles.xaml:
- `BoolToVisibilityConverter` — bool → Visibility
- `InverseBoolToVisibilityConverter` — !bool → Visibility
- `StringToVisibilityConverter` — string → Visible if not null/empty
- `StringToBrushConverter` — hex → Brush

These will be useful:
- `StringToVisibilityConverter` for showing CodeBox only when ToolResult has content
- `BoolToVisibilityConverter` for showing the tool call section

**Verdict**: No new converters needed. Reuse existing ones.

### Investigation 5: Event ordering in Streaming flow

**Scenario**: What happens when everything fires in sequence during a tool call?

```
1. Provider streams text: "Let me look at that file..."
2. Provider hits tool call finish reason
3. Provider emits EVENT:tool_use|read_file|{...}|id1
4. ChatViewModel.ProcessStreamEvent → ProcessEvent → tool_use case
   → Creates ChatMessage { IsToolCall = true, ToolName = "read_file", ... }
   → Adds to ChatMessages
   → Calls RegisterToolCall("id1", message)
5. Provider executes tool
6. Provider emits EVENT:tool_result|read_file|id1|<file content>
7. ChatViewModel.ProcessStreamEvent → ProcessEvent → tool_result case
   → Looks up _pendingToolCalls["id1"]
   → Sets message.ToolResult = "<file content>"
   → Sets message.ToolCompletedAt = DateTime.UtcNow
   → Removes from _pendingToolCalls
8. Provider streams follow-up text: "Here's what I found..."
9. After completion, ChatViewModel receives CoreChatMessage
   → Updates streaming message's final content
```

**Verdict**: The ordering works. Tool call messages appear in the chat BETWEEN
the assistant's initial text and the follow-up response — exactly the desired UX.

### Investigation 6: Will the existing TextBox/Expander show for tool calls?

**Finding**: The current template has `DataTrigger` for `Role == "System"` which
hides `MessageTextBox` and shows `SystemExpander`. Since tool call messages have
`Role == "System"`, they'll show in the expander even after we add the new
CodeBox section.

**Fix**: Add a DataTrigger to the existing template that overrides the System
behavior for tool calls:
```xml
<DataTrigger Binding="{Binding IsToolCall}" Value="True">
    <Setter TargetName="SystemExpander" Property="Visibility" Value="Collapsed" />
    <Setter TargetName="ThinkingExpander" Property="Visibility" Value="Collapsed" />
    <Setter TargetName="MessageTextBox" Property="Visibility" Value="Collapsed" />
</DataTrigger>
```

This goes in the `<DataTemplate.Triggers>` section alongside the existing
Role="System" and IsThinking triggers.

---

## Adjustments

| # | What | Why |
|---|------|-----|
| 1 | `ToolRegistry.GetOpenAITools(AppConfig)` → not overloaded, just new signature | Only one call site; no need for backward compat overload |
| 2 | CodeBox lives in `Views/Shared/`, not `Views/Tools/` | Reusable across chat, tools, future features |
| 3 | No `ToolResultLineCount` converter | Simpler to let WPF TextBox.MaxLines handle truncation natively; user can scroll |
| 4 | `SessionId` fallback: `Guid.NewGuid()` if config empty | Better than `Guid.Empty` — at least it's unique |
| 5 | Max recursion depth = 10 | Generous enough for normal AI tool usage; prevents runaway loops |
| 6 | Tool call events emitted AFTER tool call collection, not during streaming | Cleaner separation: collect first, then emit once per tool call |

---

## Final Patch Plan

| Step | File | Action |
|------|------|--------|
| 1 | `Services/Tools/SystemPrompts.cs` | 🗑️ Delete file |
| 2 | `Models/Core/AppConfig.cs` | ✏️ Add 3 `Enable*` bool properties |
| 3 | `Models/Core/ChatMessage.cs` | ✏️ Add `ToolFilePath` computed property |
| 4 | `Services/Tools/ToolRegistry.cs` | ✏️ Change `GetOpenAITools()` → `GetOpenAITools(AppConfig)` |
| 5 | `Services/CLI/NvidiaProvider.cs` | ✏️ Emit events + depth guard + SessionId fix + update GetOpenAITools call |
| 6 | `ViewModels/Chat/ChatViewModel.cs` | ✏️ Fix history filter + update tool_result handler + fix tool_use RegisterToolCall |
| 7 | `Views/Shared/CodeBox.xaml` | 🆕 Create UserControl |
| 8 | `Views/Shared/CodeBox.xaml.cs` | 🆕 Create code-behind with DPs |
| 9 | `Views/Chat/ChatView.xaml` | ✏️ Add CodeBox + IsToolCall section + triggers |
| 10 | `Views/Tools/ToolsView.xaml` | ✏️ Add per-tool checkboxes in Search tab |
| 11 | Build & verify | `dotnet build` → 0 errors, 0 warnings |

---

## Stats

| Metric | Value |
|--------|-------|
| Lines of code (new) | ~150 |
| Lines of code (modified) | ~60 |
| Lines of code (deleted) | ~14 |
| Cups of coffee ☕ | 3 (one for investigation, one for planning, one for the plan itself) |
| Systems modified | 8 (6 files + 1 delete + 1 new directory with 2 files) |
| Files created | 2 (`CodeBox.xaml`, `CodeBox.xaml.cs`) |
| Files deleted | 1 (`SystemPrompts.cs`) |
| Files modified | 6 (`AppConfig.cs`, `ChatMessage.cs`, `ToolRegistry.cs`, `NvidiaProvider.cs`, `ChatViewModel.cs`, `ChatView.xaml`, `ToolsView.xaml`) |
