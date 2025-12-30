# Phase 2: Dual-CLI Options UI & Wiring

## Objective
Implement two-tab options UI for Gemini/OpenCode tool settings, with path detection, context switching, and MVVM bindings.

## Tasks
1. **Create DualCliManager**: Service for runtime CLI switching, path validation, and context management.
2. **Enhance ToolsSettingsViewModel**: Add two tabs (Gemini, OpenCode), bind to config paths/options, detect/browse buttons.
3. **Update ToolsSettingsView.xaml**: Two-tab layout with path inputs, detect buttons, per-tool options (model, format, etc.).
4. **Wire to MainViewModel**: Integrate ToolsSettingsView in Options tab, propagate changes.
5. **Add Runtime Switching**: Allow switching active CLI in chat, update GeminiCliService accordingly.
6. **Validation & Feedback**: Path validation, error messages for invalid executables.

## Architecture
- DualCliManager: Singleton or injected service for CLI state.
- ToolsSettingsView: UserControl with TabControl, bound to ToolsSettingsViewModel.
- Config Updates: Auto-save on changes, reload in chat service.

## Acceptance Criteria
- Options tab shows two tabs with path fields and detect buttons.
- Clicking detect populates paths from FindGeminiExecutableAsync/FindOpencodeExecutableAsync.
- Browse buttons open file/folder dialogs.
- Changes persist to config.
- Chat uses selected CLI based on active tool.