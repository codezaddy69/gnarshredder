Implementation Plan - Chat Event Reporting Enhancements
2026-01-02 12:00:00
For your approval.

Todo Checklist:
[ ] Phase 1: Update GeminiCliProvider for event streaming
[ ] Phase 2: Extend ChatViewModel event processing
[ ] Phase 3: Test and verify event display

________________________

A. Directory
Draw up a Viz tree of files to be created w icons

📁 GnarShredder/
├── 📄 Services/CLI/GeminiCliProvider.cs (modified - event streaming)
└── 📄 ViewModels/Chat/ChatViewModel.cs (modified - event processing)

B. Component Tree
Draw up a Viz tree of components to be created by file

📄 GeminiCliProvider.cs
├── 📡 Event Streaming (init, message, tool_use, tool_result, error, result)
└── 🛡️ Defensive Parsing (try-catch, null checks)

📄 ChatViewModel.cs
├── 🔄 ProcessEvent Method (new - handle EVENT: types)
├── 💬 Message Bubbles (assistant messages)
└── 📋 Event Logs (tool/meta events, no bubbles)

________________________

1. Full investigation into each component to change. Breakdown of all changes to be made.
- GeminiCliProvider.cs: Modify ExecuteAsync to stream all JSON events with "EVENT:{type}|{data}" format. Add defensive parsing with try-catch for each event. Update tool_use to use "parameters" and "tool_id". Keep responseBuilder for assistant content.
- ChatViewModel.cs: Extend ProcessStreamEvent to detect "EVENT:" prefix and route to new ProcessEvent method. ProcessEvent uses switch on type: message → ProcessRegularMessage (bubbles), others → add ChatMessage with Role="Event", IsToolCall=true (no bubbles). Add logging for debugging.

2. Full investigation to track all functions or code snippets are to be moved or refactored. Add to todo list.
- No functions to move or refactor; changes are additive extensions to existing methods.

3. Make sure not to break any current systems.
- Preserve existing ProcessStreamEvent logic for non-EVENT strings.
- Keep responseBuilder and final ChatMessage unchanged.
- Event messages use existing UI triggers (IsToolCall for no bubbles).

Statistics
# of Lines of code to change: ~150
# of New functions / components: 1 (ProcessEvent method)
# of New files: 0
# of (insert funny thing from code you noticed): 1 (the JSON events are like chatty AI gossip, streaming all the drama)
# Total cups of coffee: 2

Be sure to ask Clarifying Questions
1. Which events to display? (All: init, message, tool_use, tool_result, error, result; or subset?)
2. How to format event content? (e.g., "Tool Used: read_file" vs full JSON data)
3. Should events be editable/copyable like messages?
4. Any specific styling for event logs (colors, icons)?

Make suggestions for
1. For Speed: Cache color picker selections and history loads with lazy loading to avoid UI lag.
2. For Efficiency: Use ObservableCollection for history lists with virtualization to handle large datasets.
3. For Complexity / Scalability: Implement history as a plugin-like service to allow future extensions (e.g., search, export).

**Additional Feature: Copy All to Clipboard Button**

**Location:** Status bar left of Compact button.

**Implementation:**
1. MainViewModel.cs: Add CopyAllChatCommand to copy all chat messages with metadata to clipboard.
2. MainWindow.xaml: Add button in status bar grid, shift existing buttons.

**Details:**
- Copies messages with [timestamp] Role: content format.
- Includes all message types (user, assistant, events).
- Logs success to console.

Display: Plan is viewable in plans/implementation.md