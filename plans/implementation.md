# 🏗️ Implementation Plan: Codebase Audit

## 📋 Summary

Clean up the entire GnarShredder codebase in one pass: **delete all dead code**, **bolt on defensive guards** everywhere they're missing, **add comments** to the confusing bits, and **flush out debug noise**. Net reduction of ~800 lines, zero behavior changes.

---

## 🌳 File Tree

```
plans/implementation.md                                  (this file)
├── DELETED (16 items)
│   ├── Helpers/AnimationHelper.cs
│   ├── Startup/StartupCoordinator.cs
│   ├── Views/Dialogs/ProjectPickerDialog.cs
│   ├── Services/CLI/Shared/CliOutputParser.cs
│   ├── ViewModels/Shared/StatusBarViewModel.cs
│   ├── Models/Core/NvidiaSettings.cs
│   ├── tools/*.cs (9 files)
│   ├── MethodLister/ (entire)
│   ├── ModelInfo/ (entire)
│   └── ListMethods.cs
├── MODIFIED (25 files)
│   ├── App.xaml.cs                        (DI reg fix)
│   ├── App.xaml                           (converter reg fix)
│   ├── Styles.xaml                        (style removal)
│   ├── GnarShredder.csproj                (remove Compile Remove)
│   ├── Models/Core/AppConfig.cs           (stale comment, 8 props + 3 methods removed)
│   ├── ViewModels/MainViewModel.cs        (SaveConfigCommand + StatusBar prop removed)
│   ├── ViewModels/OptionsViewModel.cs     (4 color commands removed, null guard, thread safety)
│   ├── ViewModels/ToolsViewModel.cs       (dead logger param removed)
│   ├── ViewModels/Chat/ChatViewModel.cs   (guards, dead code, comment dedup, log consolidate)
│   ├── ViewModels/Console/ConsoleViewModel.cs (HttpClient reuse fix)
│   ├── ViewModels/ImageGen/ImageGenViewModel.cs (MemoryStream using, b64 guard, magic # comments)
│   ├── ViewModels/ProjectViewModel.cs     (command injection fix, null guard, iterative dir)
│   ├── ViewModels/Project/ProjectViewModel.cs (null guard, iterative dir, TODO→logger)
│   ├── ViewModels/HistoryViewModel.cs     (null guard on ChatViewModel access)
│   ├── Services/CLI/NvidiaProvider.cs     (Process using, null-forgiving fix, IDisposable, ctor)
│   ├── Services/CLI/CliService.cs         (prompt null check)
│   ├── Services/Logging/ConsoleLogger.cs  (null guards, Application.Current safety)
│   ├── Services/HistoryService.cs         (null param guards)
│   ├── Services/Shell/BackgroundShellManager.cs (Process using, channel cap)
│   ├── Services/BackgroundTaskService.cs  (Task.Delay try-catch, channel cap)
│   ├── Views/Options/OptionsView.xaml.cs  (debug purge, timer dispose, browse consolidate)
│   ├── Views/ProjectView.xaml.cs          (debug purge)
│   ├── Views/Chat/ChatView.xaml           (dead binding removed)
│   └── Helpers/UI/GlassEffectHelper.cs    (DWM constant comment)
```

---

## 🔍 Investigation Results

- **16 dead files** identified — zero callers across the entire codebase
- **10 high-severity** defensive gaps: NRE risks, undisposed resources, command injection
- **12 medium-severity** issues: unbounded queues, thread safety, null-forgiving operators
- **35 files** with zero comments; critical magic numbers undocumented
- **~50 debug Console.WriteLine** calls to purge

---

## ✅ Needs List (62 steps)

### Phase 1: 🗑️ Delete (safe removals)
1. Delete `tools/*.cs` (9 files)
2. Delete `ListMethods.cs`
3. Delete `MethodLister/` entire
4. Delete `ModelInfo/` entire
5. Delete `Helpers/AnimationHelper.cs`
6. Delete `Startup/StartupCoordinator.cs`
7. Delete `Views/Dialogs/ProjectPickerDialog.cs`
8. Delete `Services/CLI/Shared/CliOutputParser.cs`
9. Delete `ViewModels/Shared/StatusBarViewModel.cs`
10. Delete `Models/Core/NvidiaSettings.cs`
11. Remove `<Compile Remove="tools\*.cs" />` from `.csproj`

### Phase 2: 🧹 Prune (dead code within files)
12. AppConfig.cs — delete 8 legacy properties + backing fields
13. AppConfig.cs — delete `FindGeminiExecutable()`, `FindOpencodeExecutable()`, `GetNvidiaSettings()`, `Log()`
14. AppConfig.cs — fix stale class comment
15. MainViewModel.cs — delete `SaveConfigCommand` + handler
16. MainViewModel.cs — delete `StatusBarViewModel` property + instantiation
17. OptionsViewModel.cs — delete 4 color-picker commands
18. OptionsView.xaml.cs — delete `OnTestButtonClick`
19. ChatViewModel.cs — remove `if(true)` wrappers (2 spots)
20. ChatViewModel.cs — remove duplicate comment
21. ChatViewModel.cs — remove unused `using System.Net.Http`
22. ChatViewModel.cs — consolidate redundant logs
23. App.xaml — remove 3 converter registrations
24. Styles.xaml — remove `TabButtonStyle`
25. ChatView.xaml — remove dead `DualCliManager` binding

### Phase 3: 🛡️ Defensive (null guards, disposals, safety)
26. HistoryViewModel.cs — add ctor null guard + guard ChatViewModel access
27. `ProjectViewModel.cs` (root) — add config null guard
28. `Project/ProjectViewModel.cs` — add config null guard
29. ToolsViewModel.cs — remove dead `ConsoleLogger` param
30. ConsoleLogger.cs — null guards on `entry`, `filePath`, `collection`
31. ConsoleLogger.cs — `Application.Current?.Dispatcher?.Invoke`
32. CliService.cs — prompt null guard
33. HistoryService.cs — null guards on session, command
34. NvidiaProvider.cs — `Process` `using var`
35. NvidiaProvider.cs — replace `_chatClient!` with null check
36. NvidiaProvider.cs — `IDisposable` for `PropertyChanged` unsub
37. NvidiaProvider.cs — clamp Temperature 0.0–2.0
38. NvidiaProvider.cs — remove unused `IOptions` ctor param
39. BackgroundShellManager.cs — `Process` `using var`
40. BackgroundShellManager.cs — bounded queue (Channel cap 100)
41. BackgroundTaskService.cs — `Task.Delay` try-catch
42. BackgroundTaskService.cs — bounded queue
43. ChatViewModel.cs — guards on `parts[0].Substring(6)` + `Replace`
44. ImageGenViewModel.cs — `MemoryStream` `using` (2 spots)
45. ImageGenViewModel.cs — b64 null guard
46. ConsoleViewModel.cs — inject `IHttpClientFactory`
47. OptionsViewModel.cs — dispatch UI thread on PropertyChanged
48. OptionsView.xaml.cs — dispose debounce timer

### Phase 4: 🛗 Refactor (structural changes)
49. `ProjectViewModel.cs` (root) — iterative `LoadDirectory`
50. `Project/ProjectViewModel.cs` — iterative `CreateProjectFileFromDirectory`
51. `ProjectViewModel.cs` (root) — `GitCommit`: `ProcessStartInfo.ArgumentList`
52. OptionsView.xaml.cs — consolidate `OnBrowseClick` + `OnSelectProjectFolderClick`
53. App.xaml.cs — remove `NvidiaSettings` DI registration

### Phase 5: 💬 + 🧹 Comments + Debug Cleanup
54. OptionsView.xaml.cs — purge all 20 `Console.WriteLine` DEBUG
55. ProjectView.xaml.cs — purge all 8 `Console.WriteLine` DEBUG
56. `ProjectViewModel.cs` (root) — purge all 35 `Console.WriteLine` DEBUG
57. ChatViewModel.cs — add `400k` context comment
58. ImageGenViewModel.cs — add magic number comments (`750.0`, `1.3`, `0.0001`)
59. GlassEffectHelper.cs — add DWM constant comment
60. OptionsViewModel.cs — add `Interlocked` re-entrancy comment
61. BackgroundShellManager.cs — add cross-platform comment
62. `Project/ProjectViewModel.cs` — replace `TODO` with actual `logger.LogError`

---

## 📊 Stats

| Metric | Value |
|--------|-------|
| Files deleted | 16 |
| Files modified | 25 |
| Systems modified | 7 |
| ☕ Coffee estimate | 3 |
| Net lines | ~−800 |
