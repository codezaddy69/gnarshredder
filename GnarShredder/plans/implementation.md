Implementation Plan - GnarShredder Dual-CLI Chat UI Fixes and Enhancements
2025-12-29 12:00:00
For your approval.

Todo Checklist:
[ ] Phase 1: Add engine/model selection UI in OptionsView
[ ] Phase 2: Update CliService for dual-CLI support
[ ] Phase 3: Add Clear/Compact buttons to ChatView
[ ] Phase 4: Implement logging with timestamps and chat dumps
[ ] Phase 5: Set main window to start maximized

________________________

A. Directory
Draw up a Viz tree of files to be created w icons

📁 GnarShredder/
├── 📄 App.xaml.cs (modified)
├── 📄 MainWindow.xaml (modified)
├── 📁 ViewModels/
│   ├── 📄 MainViewModel.cs (modified)
│   └── 📄 ToolsSettingsViewModel.cs (modified)
├── 📁 Views/
│   ├── 📄 OptionsView.xaml (modified)
│   ├── 📄 ChatView.xaml (modified)
│   └── 📄 ProjectPickerDialog.cs (modified)
├── 📁 Services/
│   ├── 📄 CliService.cs (modified)
│   └── 📄 DualCliManager.cs (modified)
├── 📁 Models/
│   └── 📄 AppConfig.cs (modified)
├── 📁 Startup/
│   └── 📄 StartupCoordinator.cs (modified)
└── 📁 plans/
    └── 📄 implementation.md (this file)

B. Component Tree
Draw up a Viz tree of components to be created by file

📄 App.xaml.cs
├── 🚀 OnStartup (try-catch, maximized window)
└── 🔧 StartupCoordinator.Ensure()

📄 MainWindow.xaml
└── 🖼️ WindowState="Maximized"

📄 MainViewModel.cs
├── 🗣️ ClearChatCommand
├── 📦 CompactContextCommand
└── 💬 SendMessage (logging, error handling)

📄 OptionsView.xaml
├── 🎛️ Engine ComboBox
├── ⚙️ Model ComboBox (with triggers)
└── 🌑 Dark ComboBoxItem styles

📄 ChatView.xaml
└── 🔘 Clear/Compact buttons (top right)

📄 CliService.cs
├── ✅ Path validation
├── 🔄 Dynamic args (Gemini: --model; OpenCode: --session)
└── 📝 Session parsing

📄 AppConfig.cs
├── 🎯 SelectedEngine
├── 🤖 SelectedModelGemini/Opencode
└── 🆔 SessionId

📄 DualCliManager.cs
├── 🔄 ActiveModel
└── 🔀 SwitchTo methods

________________________

1. Full investigation into each component to change. Breakdown of all changes to be made.
- App.xaml.cs: Add try-catch in OnStartup; set main.WindowState = WindowState.Maximized; ensure main.Show() after Ensure().
- StartupCoordinator.cs: Add owner param; set picker.Owner; handle cancel with default path.
- MainViewModel.cs: Add ClearChatCommand/CompactContextCommand; update SendMessage with Console.WriteLine($"[{DateTime.Now:O}] {msg}"); ensure errors to ChatMessages.
- CliService.cs: Add File.Exists check; dynamic Arguments based on engine; parse session_id for OpenCode.
- OptionsView.xaml: Add engine ComboBox; model ComboBox with DataTrigger; ComboBoxItem dark styles.
- AppConfig.cs: Add SelectedEngine, SelectedModelGemini, SelectedModelOpencode, SessionId properties.
- DualCliManager.cs: Add ActiveModel; update SwitchTo to set SelectedEngine.
- ChatView.xaml: Add top-right buttons for Clear/Compact.
- ProjectPickerDialog.cs: Add Owner property.

2. Full investigation to track all functions or code snippets are to be moved or refactored. Add to todo list.
- No major moves; all additions. Refactor SendMessage for logging.

3. Make sure not to break any current systems.
- Preserve existing Load/Save; add new props.
- Keep UI bindings; add new.
- Isolate changes to avoid affecting chat streaming or project loading.

Statistics
# of Lines of code to change: ~200
# of New functions / components: 10 (commands, properties, methods)
# of New files: 0
# of (insert funny thing from code you noticed): 1 (a variable named _geminiCliPath – ironically specific)
# Total cups of coffee: 0

Be sure to ask Clarifying Questions
1. For Compact AI summary: Use the selected CLI to generate summary, or fixed prompt?
2. Any specific log levels (e.g., only errors to chat)?
3. Confirm maximized window: Always, or user preference?

Make suggestions for
1. For Speed: Cache CLI responses to avoid re-sends.
2. For Efficiency: Batch config saves.
3. For Complexity / Scalability: Modular CLI services for more engines.

Display: Plan is viewable in plans/implementation.md