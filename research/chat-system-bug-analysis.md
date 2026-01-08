# GnarShredder Chat System Research & Bug Analysis

## Component Visualization Tree

```
GnarShredder (WPF Application)
├── MainWindow
│   ├── TabControl (Chat/Console/Project/Options)
│   └── StatusBar
│       ├── ActiveEngineDisplay
│       ├── TokenCountDisplay
│       ├── CostDisplay
│       ├── Temperature
│       └── OnlineIndicator (Green Light Animation)
│
├── ViewModels (MVVM Architecture)
│   ├── MainViewModel (Coordinator)
│   │   ├── ChatVM (ChatViewModel)
│   │   ├── ConsoleVM (ConsoleViewModel)
│   │   ├── ProjectVM (ProjectViewModel)
│   │   └── StatusBarVM (StatusBarViewModel)
│   │
│   ├── ChatViewModel (Core Issue Location)
│   │   ├── ChatMessages (ObservableCollection<ChatMessage>)
│   │   ├── SystemMessages (ObservableCollection<ChatMessage>)
│   │   ├── ProcessStreamEvent() ← HANDLES ALL EVENTS
│   │   │   ├── ProcessEvent() ← ROUTES EVENT TYPES
│   │   │   │   ├── "thinking" → Create Thinking Message
│   │   │   │   ├── "tool_use" → Create Tool Call Message
│   │   │   │   └── "text" → Create/Append Response Message
│   │   │   └── ProcessToolCall() ← HANDLES ⚙️ Tool: events
│   │   └── SendMessage() ← FINAL RESPONSE PROCESSING
│   │       └── Remove streaming messages → Replace last Assistant content
│   │
│   ├── ConsoleViewModel
│   ├── ProjectViewModel
│   └── Shared/
│       ├── ViewModelBase (INotifyPropertyChanged)
│       ├── RelayCommand
│       └── StatusBarViewModel
│
├── Services (Business Logic)
│   ├── CLI/
│   │   ├── CliService (Provider Orchestrator)
│   │   ├── DualCliManager (Provider Switcher)
│   │   ├── ICliProvider (Interface)
│   │   ├── OpencodeCliProvider ← PRIMARY ISSUE LOCATION
│   │   │   ├── ExecuteAsync() ← 60s TIMEOUT HARDCODED
│   │   │   ├── ParseToolCall() ← JSON PARSING
│   │   │   └── ProcessOutputDataReceived() ← EVENT STREAMING
│   │   └── GeminiCliProvider ← REFERENCE IMPLEMENTATION
│   │       └── Uses Configurable Timeout
│   │
│   ├── Logging/ConsoleLogger
│   ├── Shell/BackgroundShellManager
│   └── BackgroundTaskService
│
├── Views (XAML UI)
│   ├── ChatView ← UI BUG LOCATION
│   │   ├── ItemsControl (ChatMessages)
│   │   │   ├── DataTemplate
│   │   │   │   ├── Border (Bubble Styling)
│   │   │   │   │   ├── DataTrigger IsToolCall → Transparent
│   │   │   │   │   ├── DataTrigger Role="Assistant" → Purple Bubble
│   │   │   │   │   └── DataTrigger Role="System" → Transparent
│   │   │   │   ├── TextBox (Message Content)
│   │   │   │   └── Expander (System/Thinking Messages)
│   │   │   │       └── ThinkingExpander (Grey Background)
│   │   │   └── DataTrigger IsThinking → Show ThinkingExpander
│   │   └── Input Controls
│   │
│   ├── ConsoleView
│   ├── ProjectView
│   └── OptionsView (Has Timeout Slider)
│
├── Models (Data Structures)
│   ├── Core/
│   │   ├── ChatMessage ← MESSAGE ROLE/CONTENT BUG
│   │   │   ├── Role (Assistant/System/Tool)
│   │   │   ├── Content (Text)
│   │   │   ├── IsStreaming (Animation)
│   │   │   ├── IsThinking (UI Flag)
│   │   │   └── IsToolCall (UI Flag)
│   │   ├── AppConfig ← TIMEOUT CONFIG
│   │   └── ProjectFile
│   └── Console/ConsoleLogEntry
│
└── Event Flow (Critical Path)
    User Input → SendMessage() → CliService → OpencodeCliProvider
    ↓
    CLI Process Starts (60s timeout) → JSON Stream Events
    ↓
    step_start → Thinking Message (Role="Assistant") ← BUG: Purple bubble
    ↓
    tool_use → Tool Call Messages (Role="System")
    ↓
    text → Response Message (Role="Assistant", IsStreaming=true)
    ↓
    Process Completes → Remove streaming → Replace last Assistant content
    ↓
    BUG: Thinking content replaced if it's last Assistant message
```

## Research Findings

### Critical Bug #1: Thinking Message UI Corruption

**Location**: `ChatViewModel.cs:414-423` + `ChatView.xaml:47-56`

**Problem**: Thinking messages appear in purple "Assistant" bubbles with grey expander content inside, creating confusing nested styling.

**Root Cause**:
- Thinking messages created with `Role = "Assistant"` → triggers purple bubble styling
- `IsThinking = true` → shows grey `ThinkingExpander` inside purple bubble
- Result: "Grey box inside chat bubble" visual bug

**Evidence**: XAML DataTrigger `Role="Assistant"` applies `AiBubbleColor` (purple), while `ThinkingExpander` uses `SecondaryBrush` (grey).

**Impact**: Poor UX - thinking indicators look like malformed chat bubbles.

### Critical Bug #2: Silent Crash on Multi-Tool Queries

**Location**: `OpencodeCliProvider.cs:216` + `ChatViewModel.cs:201-206`

**Problem**: Queries with multiple tool calls timeout after 60 seconds, killing process with no user feedback.

**Root Cause**:
- Hardcoded 60-second timeout in OpencodeCliProvider
- Tool calls processed sequentially (not parallel)
- Each tool call includes full result output
- 7 tool calls × processing overhead > 60s limit

**Evidence**: Logs show 7 successful tool calls in 27 seconds, but total operation exceeded 60s timeout.

**Impact**: Silent failure - users see partial results then "responses stop" with no explanation.

### Critical Bug #3: Thinking→Response Transition Failure

**Location**: `ChatViewModel.cs:154-175`

**Problem**: Thinking messages get replaced by final response content instead of staying visible.

**Root Cause**:
1. Thinking message: `Role = "Assistant"`, `IsThinking = true` (not streaming)
2. Response streams: New message `Role = "Assistant"`, `IsStreaming = true`
3. Final processing: Removes streaming messages, replaces **last Assistant** content
4. **BUG**: If thinking is last Assistant message, its content gets overwritten

**Evidence**: `SendMessage()` removes `IsStreaming=true` messages, then checks `lastMessage.Role == "Assistant"` for replacement.

**Impact**: Thinking indicators disappear, replaced by response text.

### Provider Inconsistency Bug

**Location**: `OpencodeCliProvider.cs:216` vs `GeminiCliProvider.cs:193`

**Problem**: OpenCode hardcodes 60s timeout, Gemini uses configurable 300s.

**Root Cause**: Inconsistent timeout handling between providers.

**Evidence**:
- Gemini: `TimeSpan.FromSeconds(_config.CliTimeoutSeconds)` (default 300s)
- OpenCode: `TimeSpan.FromSeconds(60)` (hardcoded)

**Impact**: OpenCode artificially limited compared to Gemini.

### Tool Call Detection Bug

**Location**: `ChatViewModel.cs:167,172`

**Problem**: Incorrect tool call detection could cause false styling.

**Root Cause**: Checks for `"?? Tool:"` but actual format is `"⚙️ Tool: name|args|id"`.

**Evidence**: Leftover code from different format - tool calls handled separately anyway.

**Impact**: Potential false positives in message styling.

## Glossary

### Core Components
- **MVVM**: Model-View-ViewModel architecture used by WPF
- **WPF**: Windows Presentation Foundation - UI framework
- **ObservableCollection**: WPF collection that notifies UI of changes
- **INotifyPropertyChanged**: Interface for data binding notifications
- **DataTrigger**: XAML styling based on data values

### Event Types
- **step_start**: CLI event indicating AI thinking/processing start
- **tool_use**: CLI event for tool execution (with complete results)
- **text**: CLI event for AI response text chunks
- **step_finish**: CLI event for processing completion with metrics

### UI Concepts
- **Bubble Styling**: Colored rounded rectangles for chat messages
- **Expander**: Collapsible UI element for detailed content
- **DataTemplate**: XAML template for displaying data objects
- **Streaming Cursor**: Animated cursor (▊) during message generation

### CLI Concepts
- **Session ID**: Unique identifier for conversation continuity
- **Tool Call ID**: Unique identifier for each tool execution
- **JSON Streaming**: Real-time event delivery via stdout
- **CancellationToken**: .NET mechanism for cooperative cancellation

## FAQ

### Q: Why do thinking messages appear in purple bubbles?
**A**: They use `Role = "Assistant"` which triggers purple bubble styling, but contain `IsThinking = true` which adds a grey expander inside.

### Q: Why does the app crash on complex queries?
**A**: OpenCode CLI has a 60-second timeout, but multi-tool queries take longer due to sequential processing of tool calls with full result output.

### Q: Why do thinking messages disappear?
**A**: The final response processing removes streaming messages then replaces the last "Assistant" role message content. If thinking is the last Assistant message, it gets overwritten.

### Q: Why is there no error message when queries timeout?
**A**: The `OperationCanceledException` handler only logs to console, doesn't show user-visible messages.

### Q: Why does OpenCode timeout at 60s but Gemini at 300s?
**A**: Gemini uses configurable `CliTimeoutSeconds` from AppConfig, OpenCode hardcodes 60 seconds.

### Q: What's the difference between tool calls and regular messages?
**A**: Tool calls are separate system messages with `Role = "System"` and `IsToolCall = true`. Regular messages use `Role = "Assistant"` with streaming.

### Q: Why are tool calls processed sequentially?
**A**: Each `tool_use` event contains complete results, requiring full execution before the next tool starts.

### Q: What's the component hierarchy?
**A**: MainWindow → TabControl → Views → ViewModels → Services → Models, with event flow: Input → ViewModel → Service → CLI → JSON Events → UI Updates.

### Q: Why use JSON streaming instead of simple text output?
**A**: Enables real-time UI updates, progress indicators, tool call visibility, and structured metadata (tokens, cost, session IDs).

### Q: What's the difference between OpenCode and Gemini CLI providers?
**A**: OpenCode sends `step_start` thinking events and uses different JSON structure. Gemini has configurable timeout and different event handling.

## Implementation Plan Summary

### Phase 1: Core Fixes (20 min)
1. **Fix Thinking Role**: `ChatViewModel.cs:418` `Role = "Assistant"` → `Role = "System"`
2. **Fix OpenCode Timeout**: `OpencodeCliProvider.cs:216` `60` → `_config.CliTimeoutSeconds`
3. **Remove Tool Check**: Delete `Contains("?? Tool:")` checks

### Phase 2: UX Improvements (10 min)
4. **Add Timeout Messages**: User-visible error for cancellations/timeouts

### Phase 3: Testing (30 min)
5. **Verify Fixes**: Thinking stays visible, multi-tool queries work, proper error messages

### Success Criteria
- ✅ Thinking displays as system message (no purple bubble)
- ✅ Response appears in separate Assistant bubble
- ✅ Multi-tool queries complete without 60s timeout
- ✅ Clear error messages on timeout/cancellation
- ✅ Consistent behavior between OpenCode and Gemini providers