Archived from: plans/implementation-plan-v2.0.md
Original content preserved for reference.

# Implementation Plan: GnarShredder - Multi-CLI Support

**Plan Version**: 2.0  
**Created**: 2025-12-29 09:45:17 UTC  
**Purpose**: Create a WPF application that requires project folder selection before chatting and auto-detects gemini-cli/opencode on startup.

## Clarifying Questions
1. **Tab Organization**: Should I keep separate tabs for each tool, or combine related options?
2. **Advanced Options**: Should I hide complex options (MCP, agents) behind an "Advanced" section?
3. **Model Population**: Should model dropdowns be populated dynamically by querying tools?
4. **Validation**: How strict should path validation be (warn vs block)?
5. **Plan File Location**: Should the implementation plan be saved to `plans/implementation.md` instead of `plans/archive/`?

## Phase 1: Enhanced AppConfig & Detection

### Files to Create/Modify
- `Models/AppConfig.cs` - Add multi-CLI support
- `Models/AppConfig.cs` - Add `OpencodeCliPath` property
- `Models/AppConfig.cs` - Update `FindGeminiCliExecutable()` for gemini-cli
- `Models/AppConfig.cs` - Add `FindOpencodeExecutable()` for opencode

### Files to Create
- `ViewModels/MainViewModel.cs` - Update startup detection
- `ViewModels/MainViewModel.cs` - Add project folder enforcement
- `ViewModels/MainViewModel.cs` - Save config on changes

### Files to Create
- `Views/OptionsView.xaml` - Add opencode path field and browser
- `Views/OptionsView.xaml.cs` - Add opencode browse logic

### New Classes to Create
- `Models/CliTool.cs` - Enum for CLI tools
- `Models/CliToolInfo.cs` - Tool metadata class

### Key Features to Implement
1. Auto-detect both tools on startup
2. Show detection status in Options panel
3. Enforce project directory selection before chat access
4. Tool switching in chat interface
5. Compatible JSON output formats (stream-json)

## Phase 2: Project Folder Enforcement

### Implementation
1. Add `ProjectDirectoryRequired` check in MainViewModel
2. Show modal dialog if no directory set
3. Prevent chat tab switching without directory
4. Display selected project in chat header

### Modal Dialog to Create
- `Views/ProjectPickerDialog.xaml` - Modal window
- `Views/ProjectPickerDialog.xaml.cs` - Code-behind
- Folder browser with validation
- Auto-save to config on OK
- Cancel keeps app usable without directory

## Phase 3: Tool Switching & Multi-CLI Support

### Implementation
1. Update `Services/CliService.cs` - Support multiple CLI tools
2. Add `ViewModels/MainViewModel.cs` - Tool selector dropdown
3. Update chat interface header - Tool selector + Project path
4. Model-specific options for each tool

## Phase 4: Clear Context Feature

### Implementation
1. Add `ViewModels/MainViewModel.cs` - ClearContext method
2. Add `Views/ChatView.xaml` - "Clear Context" button
3. Confirmation dialog to prevent accidental loss

## Phase 5: UI Polish & Status

### Implementation
1. Status indicators in chat header (Tool detected, Project set)
2. Tool selector dropdown in chat interface
3. Visual feedback (green/red indicators)

## Phase 6: Testing & Validation

### Test Cases
1. Startup detection with both tools installed
2. Tool switching with config persistence
3. Project folder picker modal behavior
4. JSON format compatibility verification
5. Path validation and fallback

## Phase 7: Documentation

### Files to Update
1. `README.md` - Document all new features
2. `CHANGELOG.md` - Add all changes to changelog
3. Code comments for new features

## Success Criteria

1. **Multi-Tool Support**: Switch between gemini-cli and opencode
2. **Auto-Detection**: Both tools detected on startup
3. **Project Folder**: Required modal before chat access
4. **Tool Switching**: Maintain context across switches
5. **Config Persistence**: All settings saved automatically
6. **Error Handling**: Graceful fallbacks if tools not found

## Implementation Order

1. AppConfig & Detection (foundation)
2. Options Panel UI updates
3. Project Folder Modal & Enforcement
4. Tool Switching & Chat Integration
5. Clear Context Feature
6. UI Polish & Status Indicators
7. Testing & Validation
8. Documentation updates

## Dependencies

- None (all built-in WPF and .NET 10)

## Risks

**Low**: Path detection failures
**Medium**: Opencode executable name uncertainty
**High**: Modal blocking UX

## Mitigations

1. Timeout detection (3 seconds max)
2. Add "Skip" option for advanced users
3. Test context switching thoroughly
4. Error recovery for failed switches

## Questions for User

1. **Opencode Executable**: What's the exact filename in `C:\Program Files\OpencodeUI\OpenCode`? (OpenCode.exe, opencode.exe, etc.)

## Plan Status

**ARCHIVED**: This plan has been archived to `plans/archive/implementation-plan-backup-v2.0.md`
**READY FOR IMPLEMENTATION**: All features designed, dependencies verified, risks assessed. Ready to begin coding phase.

**Estimated Effort**: 6-8 hours of focused development
**Files to Modify**: 9 files (AppConfig, CliTool, CliToolInfo, MainViewModel, OptionsView, ProjectPickerDialog)
**Files to Create**: 3 files (ProjectPickerDialog.xaml/cs)
