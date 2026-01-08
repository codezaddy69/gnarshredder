# GnarShredder: Refactoring & Feature Implementation Plan

Date: 2026-01-01
Status: Approved

## Overview
This plan reorganizes the GnarShredder codebase to eliminate monolithic code, implements missing features from the proposal, and establishes a clean, maintainable architecture with proper separation of concerns.

---

## Phase 1: Project Reorganization & Architecture Cleanup

### 1.1 Create New Folder Structure

**Create the following folders:**
- `Models/Core/` - Core domain models
- `Models/Console/` - Console-specific models
- `ViewModels/Main/` - Main coordinator VM
- `ViewModels/Chat/` - Chat feature VM
- `ViewModels/Console/` - Console feature VM
- `ViewModels/Project/` - Project browser VM
- `ViewModels/Shared/` - Shared VM utilities
- `ViewModels/Converters/` - Value converters by domain
- `Views/Chat/` - Chat UI components
- `Views/Console/` - Console UI components
- `Views/Project/` - Project browser UI
- `Views/Options/` - Settings UI
- `Views/Dialogs/` - Dialog windows
- `Views/Controls/` - Reusable custom controls
- `Services/CLI/` - CLI providers
- `Services/CLI/Shared/` - Shared CLI utilities
- `Services/Shell/` - Shell operations
- `Services/Logging/` - Logging services
- `Services/Animation/` - Animation services (new)
- `Services/Backup/` - File backup services (new)
- `Services/Git/` - Git integration (new)
- `Services/Tasks/` - Background task management (new)
- `Helpers/UI/` - UI helpers
- `Helpers/Extensions/` - Extension methods
- `Resources/Styles/` - Organized XAML styles
- `Resources/Animations/` - Animation resources

### 1.2 Move Existing Files

**Models reorganization:**
- `Models/AppConfig.cs` → `Models/Core/AppConfig.cs`
- `Models/ChatMessage.cs` → `Models/Core/ChatMessage.cs`
- `Models/ProjectFile.cs` → `Models/Core/ProjectFile.cs`
- `Models/ConsoleLogEntry.cs` → `Models/Console/ConsoleLogEntry.cs`

**ViewModels reorganization:**
- `ViewModels/RelayCommand.cs` → `ViewModels/Shared/RelayCommand.cs`
- `ViewModels/ValueConverters.cs` → Split into:
  - `ViewModels/Converters/ChatConverters.cs` (RoleToBrushConverter)
  - `ViewModels/Converters/UIConverters.cs` (Bool/String/Visibility converters)

**Views reorganization:**
- `Views/ChatView.xaml[.cs]` → `Views/Chat/ChatView.xaml[.cs]`
- `Views/ConsoleView.xaml[.cs]` → `Views/Console/ConsoleView.xaml[.cs]`
- `Views/ProjectView.xaml[.cs]` → `Views/Project/ProjectView.xaml[.cs]`
- `Views/OptionsView.xaml[.cs]` → `Views/Options/OptionsView.xaml[.cs]`
- `Views/ProjectPickerDialog.cs` → `Views/Dialogs/ProjectPickerDialog.cs`
- `Views/StartupProgressWindow.cs` → `Views/Dialogs/StartupProgressWindow.cs`

**Services reorganization:**
- `Services/GeminiCliProvider.cs` → `Services/CLI/GeminiCliProvider.cs`
- `Services/OpencodeCliProvider.cs` → `Services/CLI/OpencodeCliProvider.cs`
- `Services/ICliProvider.cs` → `Services/CLI/ICliProvider.cs`
- `Services/CliService.cs` → `Services/CLI/CliService.cs`
- `Services/DualCliManager.cs` → `Services/CLI/DualCliManager.cs`
- `Services/BackgroundShellManager.cs` → `Services/Shell/BackgroundShellManager.cs`
- `Services/ConsoleLogger.cs` → `Services/Logging/ConsoleLogger.cs`

**Helpers reorganization:**
- `Helpers/GlassEffectHelper.cs` → `Helpers/UI/GlassEffectHelper.cs`

### 1.3 Split MainViewModel (CRITICAL)

**Current file:** `ViewModels/MainViewModel.cs` (533 lines - MONOLITHIC)

**Extract into separate ViewModels:**

**A. Create `ViewModels/Chat/ChatViewModel.cs`**
- Properties: `ChatMessages`, `InputText`, `IsProcessing`, `CurrentSessionId`, `TotalTokens`, `TotalCost`
- Commands: `SendMessageCommand`, `CancelCommand`, `ClearChatCommand`, `CompactChatCommand`
- Methods: `SendMessage()`, `CancelOperation()`, `ClearChat()`, `CompactChat()`
- Status bar updates: `TokenCountDisplay`, `CostDisplay`, `CurrentSessionId`

**B. Create `ViewModels/Console/ConsoleViewModel.cs`**
- Properties: `ConsoleLog`, `ConsoleInputText`
- Commands: `RunCommandCommand`, `ClearConsoleCommand`, `SaveConsoleCommand`
- Methods: `RunCommand()`, `ClearConsole()`, `SaveConsole()`
- Dependencies: `BackgroundShellManager`, `ConsoleLogger`

**C. Create `ViewModels/Project/ProjectViewModel.cs`**
- Properties: `ProjectFiles`, `SelectedFile`, `FileTreeRoot`, `FileContent`, `CurrentPath`
- Commands: `RefreshCommand`, `OpenFileCommand`, `EditFileCommand`, `BackupFileCommand`, `GitCommitFileCommand`
- Methods: `LoadProjectFiles()`, `GetFileType()`, `LoadFileTree()`, `PreviewFile()`

**D. Create `ViewModels/Shared/StatusBarViewModel.cs`**
- Properties: `ActiveEngineDisplay`, `TokenCountDisplay`, `CostDisplay`, `Temperature`, `IsOnline`
- Methods: `UpdateOnlineStatus()`, `StartOnlineCheck()` (6-second polling)
- Online indicator logic with green light animation

**E. Reduce `ViewModels/Main/MainViewModel.cs`**
- Keep only: Tab selection, config management, VM coordination
- Properties: `SelectedTab`, `Config`, `ChatVM`, `ConsoleVM`, `ProjectVM`, `StatusBarVM`
- Commands: `SelectTabCommand`, `SaveConfigCommand`
- Initialization: Create and wire up child ViewModels

**F. Create `ViewModels/Shared/ViewModelBase.cs`**
- Base class with `INotifyPropertyChanged` implementation
- Common helper methods: `OnPropertyChanged()`, `SetProperty<T>()`
- All ViewModels inherit from this

### 1.4 Extract Shared CLI Logic

**Create `Services/CLI/Shared/CliOutputParser.cs`**
- Extract common JSON stream parsing from GeminiCliProvider and OpencodeCliProvider
- Methods: `ParseStreamJson()`, `ParseEvent()`, `ExtractMetadata()`
- Reduce duplication between the two providers

### 1.5 Update Namespace References

**Update all XAML files:**
- Change `xmlns:views="clr-namespace:GnarShredder.Views"` to specific paths
- Update `xmlns:converters="clr-namespace:GnarShredder.ViewModels.Converters"`
- Update DataContext bindings to use new ViewModel locations

**Update all .cs files:**
- Update `using` statements to reflect new folder structure
- Fix references in dependency injection/instantiation

**Critical files to update:**
- `App.xaml` / `App.xaml.cs` - Resource dictionary paths
- `MainWindow.xaml` - View imports
- `Styles.xaml` - May need to move to `Resources/Styles/Merged.xaml`

---

_[Full plan continues with Phases 2-5, see file for complete details]_

---

## Implementation Order

**Week 1: Reorganization**
1. Create all new folders
2. Move existing files to new locations
3. Update all namespaces and using statements
4. Split MainViewModel into specialized ViewModels
5. Test that application builds and runs

**Week 2: Chat Enhancements**
1. Implement ChatAnimationService
2. Create VortexIndicator control
3. Add slide/fade animations to chat bubbles
4. Update input box (multi-line, shadow)
5. Implement Agent dropdown and online status indicator

**Week 3: Project Tab Rebuild**
1. Create FileTreeNode model
2. Build FileTreeView and FolderContentsView components
3. Implement FileViewerView with syntax highlighting
4. Add GridSplitters for resizable panes

**Week 4: External Tools & Background Tasks**
1. Create FileBackupService and GitService
2. Implement external editor integration
3. Create BackgroundTaskManager
4. Final testing and bug fixes

---

## Statistics

- Lines of code to refactor: ~2,500+
- New files to create: 30+
- Files to move: 20+
- ViewModels to split from MainViewModel: 4
- New services: 8
- New UI controls: 6
- NuGet packages to add: 1 (AvalonEdit)

See full plan for complete phase details and testing checklist.
