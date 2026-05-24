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
- Methods: `UpdateOnlineStatus()`, `StartOnlineCheck()` (6‑second polling)
- Online indicator logic with green‑light animation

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

_[Full plan continues with Phases 2‑5, see file for complete details]_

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
4. Update input box (multi‑line, shadow)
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

---

## Migration to NVIDIA OpenAI‑compatible API

### 🎯 Plan summary
We’ll replace the old Opencode/Gemini CLI‑based AI providers with a single, HTTP‑based `NvidiaProvider` that uses the OpenAI .NET SDK and `IHttpClientFactory`. Configuration is moved to a **strong‑typed `NvidiaSettings`** (environment variables + User‑Secrets). UI options are simplified to plain text boxes, and a **provider selector ComboBox** persists the selected provider in `AppConfig.ProviderName`. All dead CLI code is removed. The application now runs a **full Generic Host** for future scalability.

### 🌳 Viz tree – components (single line)
```
📦 GnarShredder
 ├─ 📂 Models
 │   ├─ 🗂 Core
 │   │   ├─ 📄 AppConfig.cs            ← new ProviderName & NVIDIA fields
 │   │   └─ 📄 NvidiaSettings.cs       ← typed config (API key, URL, model)
 │   └─ 🗂 Chat
 │       └─ 📄 ChatMessage.cs
 ├─ 📂 Services
 │   └─ 🗂 CLI
 │       ├─ 📄 NvidiaProvider.cs      ← new ICliProvider implementation
 │       └─ 📄 CliService.cs           ← thin wrapper around a provider
 ├─ 📂 ViewModels
 │   ├─ 📄 OptionsViewModel.cs        ← expose NvidiaSettings, drop CLI props
 │   └─ 📄 MainViewModel.cs            ← instantiate NvidiaProvider, remove DualCliManager
 ├─ 📂 Views
 │   └─ 🗂 Options
 │        ├─ 📄 OptionsView.xaml          ← ComboBox + TextBoxes for API settings
 │        └─ 📄 OptionsView.xaml.cs
 ├─ 📄 GnarShredder.csproj               ← add OpenAI & HttpClient packages
 └─ 📂 Docs (README, etc.)   ← updated docs, gap‑analysis, migration notes
```

### 📁 Files involved
```
📂 GnarShredder
 ├─ 📄 GnarShredder.csproj
 ├─ 📂 Models/Core
 │   ├─ 📄 AppConfig.cs
 │   └─ 📄 NvidiaSettings.cs   (new)
 ├─ 📂 Services/CLI
 │   ├─ 📄 NvidiaProvider.cs   (new)
 │   └─ 📄 CliService.cs
 ├─ 📂 ViewModels
 │   └─ 📄 OptionsViewModel.cs
 ├─ 📂 Views/Options
 │   ├─ 📄 OptionsView.xaml
 │   └─ 📄 OptionsView.xaml.cs
 ├─ 📄 MainViewModel.cs
 └─ 📂 Docs (README, gap‑analysis, etc.)
```

### 🛠️ Systems involved
- **Configuration** – Microsoft.Extensions.Configuration (JSON, env‑vars, User‑Secrets)
- **HTTP / SDK** – OpenAI .NET SDK + HttpClientFactory
- **UI** – WPF MVVM (Options view, data‑binding)
- **Core logic** – `ICliProvider` contract → `NvidiaProvider`

### 📖 Glossary
| Term | Meaning |
|------|---------|
| **ICliProvider** | Interface already used for Gemini/Opencode – now implemented by `NvidiaProvider`. |
| **NvidiaProvider** | New class that talks to `https://integrate.api.nvidia.com/v1` using the OpenAI SDK. |
| **IHttpClientFactory** | Microsoft‑recommended factory for reusable `HttpClient`s – avoids socket exhaustion. |
| **NvidiaSettings** | POCO bound via the *options pattern* (`IOptions<NvidiaSettings>`). Holds API key, base URL, model. |
| **User‑Secrets** | Development‑time secret storage (`dotnet user-secrets`). |
| **Env‑var** | Runtime environment variable (`NVIDIA_API_KEY`). |
| **Streaming** | Incremental “server‑sent events” JSON payloads turned into UI text via `onStreamEvent`. |

### 🕵️ Investigation results
- **Current CLI providers** use `Process.Start`; they will be removed.
- **`ICliProvider`** contract matches our new provider signature.
- **Configuration** currently loads only JSON; we will add `AddEnvironmentVariables()` and `AddUserSecrets()` and bind a typed `NvidiaSettings`.
- **OpenAI .NET SDK** offers `ChatClient.CompleteChatStreamingAsync` → perfect for real‑time UI.
- **WPF MVVM** already uses OptionsView with file‑pickers; we will replace those with TextBoxes.
- **HttpClient best‑practice** recommends `IHttpClientFactory`; we will register it in a **Generic Host**.
- **Project file** lacks OpenAI reference – we will add it.

### ✅ Needs list (organized by file & system)
#### GnarShredder.csproj
- Add NuGet packages: `OpenAI`, `Microsoft.Extensions.Http`.
#### Models/Core/AppConfig.cs
- Remove legacy CLI fields, add `ProviderName`, `NvidiaApiKey`, `NvidiaBaseUrl`, `NvidiaModel`.
- Keep old fields in JSON for now (unused). 
#### Models/Core/NvidiaSettings.cs *(new)*
- POCO with `ApiKey`, `BaseUrl`, `Model`.
#### Services/CLI/NvidiaProvider.cs *(new)*
- Implements `ICliProvider` using `IHttpClientFactory` + OpenAI SDK streaming.
#### Services/CLI/CliService.cs
- Constructor now receives any `ICliProvider`; remove path validation.
#### Delete dead files
- `GeminiCliProvider.cs`, `OpencodeCliProvider.cs`, `DualCliManager.cs`.
#### MainViewModel.cs
- Remove `DualCliManager` logic.
- Build a **Generic Host** (see App.xaml.cs) and resolve `ICliProvider` via DI.
- Wire `_cliService = new CliService(nvidiaProvider, _consoleLogger, _config);`
#### OptionsViewModel.cs
- Expose `ProviderName`, `NvidiaApiKey`, `NvidiaBaseUrl`, `NvidiaModel`.
- Drop any references to `GeminiCliPath`/`OpencodeCliPath`.
#### OptionsView.xaml
- Add ComboBox bound to `ProviderName` (single entry “NVIDIA – OpenAI‑compatible”).
- Add three TextBoxes for API key (masked), Base URL, Model.
- Remove old Browse‑Executable UI.
#### OptionsView.xaml.cs
- Delete file‑dialog handling code.
#### StartupCoordinator.cs
- Delete auto‑detect blocks for Gemini / Opencode executables.
#### StatusBarViewModel.cs
- Show “NVIDIA” + model instead of engine name.
#### Docs/README.md
- Remove CLI installation instructions.
- Add Configuration section (env‑var `NVIDIA_API_KEY`, `.env` placeholder, provider selector).
#### Docs/Research/gap‑analysis.md *(new)*
- Table summarising gaps (CLI fields, DualCliManager, auto‑detect, process‑based execution, etc.) and how they’re solved.
#### Tests (if any)
- Update any test that uses old providers to use `NvidiaProvider` or a mock `ICliProvider`.

### 🔍 Needs investigation (open questions)
1. **User‑Secrets ID** – Does the project already have `<UserSecretsId>`? If not we’ll run `dotnet user-secrets init`.
2. **DI placement** – We’ll create a full Generic Host in `App.xaml.cs` (your scalability choice).
3. **PasswordBox binding** – We’ll use a normal `TextBox` with `PasswordChar="●"` for simplicity.
4. **Legacy config cleanup** – You opted to keep old keys for now; no migration needed yet.
5. **Session ID handling** – NVIDIA may return a session ID; we’ll store it in `AppConfig.SessionId` if present.

### 🔧 Adjustments based on investigation
- Implement a tiny DI bootstrap in `App.xaml.cs` (full host) as per your scalability choice.
- Add a helper `AppConfig.GetNvidiaSettings()` to map the three fields into a `NvidiaSettings` instance.
- Keep legacy CLI keys untouched in the JSON – they’ll be ignored by the new code.
- Use a masked `TextBox` for the API key instead of `PasswordBox` for easier binding.

### 📦 Final patch plan (order of execution)
1. Add NuGet packages.
2. Create `NvidiaSettings.cs`.
3. Edit `AppConfig.cs` (add ProviderName + NVIDIA fields, keep legacy fields).
4. Implement `NvidiaProvider.cs`.
5. Refactor `CliService.cs`.
6. Delete dead CLI files.
7. Add Generic Host in `App.xaml.cs` (register HttpClientFactory, OpenAIClient, NvidiaProvider, etc.).
8. Update `MainViewModel.cs` (remove DualCliManager, resolve provider via DI).
9. Update `OptionsViewModel.cs` (expose new settings).
10. Rewrite `OptionsView.xaml` (ComboBox + TextBoxes).
11. Trim `OptionsView.xaml.cs`.
12. Simplify `StartupCoordinator.cs`.
13. Adjust `StatusBarViewModel.cs`.
14. Update documentation (`README.md`, `gap‑analysis.md`).
15. Run build + manual smoke‑test (start app, set dummy API key, send a chat message, watch streaming).

### 📊 Stats (estimate)
- **Lines of code added**: ~250 LOC
- **Lines of code removed**: ~300 LOC (dead providers, UI sections, detection logic)
- **Cups of coffee**: ☕☕☕
- **Systems modified**: Configuration, HTTP/SDK, DI/Host, UI (WPF MVVM), Core app logic, Docs

### ❓ Clarifying questions (click a choice)
1. **Provider selector persistence** – Store `ProviderName` in config (recommended) or UI‑only? 
   - (Risk Low) Store in config – future‑proof.
   - (Risk Medium) UI‑only – simpler now.
   - (Risk High) Full provider registry service – more complex.
2. **Legacy config cleanup** – One‑time removal of old CLI keys now, keep them for now, or set up a migration framework? 
   - (Risk Low) Remove now – tidy.
   - (Risk Medium) Keep them – minimal code change.
   - (Risk High) Migration framework – future‑proof but extra work.
3. **DI / HttpClientFactory placement** – Mini ServiceCollection in MainViewModel, App.xaml.cs, or full Generic Host? 
   - (Risk Low) Mini ServiceCollection in MainViewModel.
   - (Risk Medium) Wire it up in App.xaml.cs.
   - (Risk High) Full Generic Host (your scalability choice).

*Pick the option you prefer for each question and we’ll finalize the implementation!*