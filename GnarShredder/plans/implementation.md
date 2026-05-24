# Implementation Plan — A+B+C Stability Fixes

Dog‑fooding our own app with `dir` and `cls`? Nice. Now let's make it not crash when you type in a password box. 🍝 → 🏗️

---

## 🌳 Viz Tree — Systems & Data Flow

```
🔐 User types API key
│
├─▶ OptionsView.xaml.cs (OnApiKeyPasswordChanged)
│   │
│   ├─ BEFORE: writes to Config on EVERY keystroke 😱
│   └─ AFTER:  debounces via DispatcherTimer 😌
│
├─▶ AppConfig.NvidiaApiKey setter
│   │
│   ├─ BEFORE: fires PropertyChanged even if value didn't change
│   └─ AFTER:  guards with value-equality check
│
├─▶ OptionsViewModel.Config_PropertyChanged
│   │
│   ├─ BEFORE: triggers RefreshModelsAsync() on NvidiaApiKey change
│   └─ AFTER:  only triggers on NvidiaModelSort (removes NvidiaApiKey)
│
├─▶ NvidiaProvider.Config_PropertyChanged
│   │   fires InitializeClient() — stays (needed for real key changes)
│
└─▶ MainViewModel anonymous handler
        calls _config.Save() — stays (auto-persist is desired behavior)
```

---

## 🌳 Viz Tree — Files Involved

```
📁 GnarShredder/
├── 📄 ViewModels/OptionsViewModel.cs   [MODIFIED]
│   ├── + _refreshBusy field (Interlocked guard)
│   ├── ~ RefreshModelsAsync() ← Dispatcher marshal + concurrent guard
│   └── ~ Config_PropertyChanged() ← narrower filter, removed NvidiaApiKey
│
├── 📄 Views/Options/OptionsView.xaml.cs [MODIFIED]
│   ├── + _debounceTimer field (DispatcherTimer, 300ms)
│   ├── + Unloaded handler (kill timer)
│   ├── ~ OptionsView_Loaded() ← remove RefreshModelsAsync() call
│   └── ~ OnApiKeyPasswordChanged() ← debounce instead of direct write
│
├── 📄 Models/Core/AppConfig.cs         [MODIFIED]
│   └── ~ NvidiaApiKey setter ← value-equality guard
│
├── 📄 Services/CLI/NvidiaProvider.cs   [MODIFIED]
│   └── ~ InitializeClient() ← null/empty guard for baseUrl & model
│
├── 📄 Views/Options/OptionsView.xaml    [NO CHANGE]
└── 📄 ViewModels/MainViewModel.cs       [NO CHANGE]
```

---

## 🌳 Viz Tree — Systems Involved

```
┌──────────────────────────────────────────────────┐
│                  OptionsViewModel                 │
│  ┌────────────┐  ┌──────────────────────────┐    │
│  │ Available  │  │  Config_PropertyChanged  │    │
│  │ Models     │  │  (event handler)         │    │
│  │ (ObsColl)  │  └──────────────────────────┘    │
│  └────────────┘                                   │
└──────────────────────────────────────────────────┘
         │                        ▲
         │ calls                  │ subscribes
         ▼                        │
┌──────────────────────────────────┴────────────────┐
│                    AppConfig                       │
│  ┌──────────────────────────────────────────┐     │
│  │ NvidiaApiKey { set; }                    │     │
│  │   fires PropertyChanged                 │     │
│  │   → was: unconditionally                │     │
│  │   → now: guards value equality          │     │
│  └──────────────────────────────────────────┘     │
└──────────────────────────────────────────────────┘
         │
         │ PropertyChanged fires to:
         ├── OptionsViewModel
         ├── NvidiaProvider
         └── MainViewModel (auto-save)

┌──────────────────────────────────────────────────┐
│                 OptionsView.xaml.cs               │
│  ┌──────────────┐   ┌───────────────────────┐    │
│  │ OnApiKey     │   │ OptionsView_Loaded    │    │
│  │ PasswordChgd │   │ (removes dup refresh) │    │
│  │ (debounced)  │   └───────────────────────┘    │
│  └──────────────┘                                 │
└──────────────────────────────────────────────────┘
```

---

## 📖 Glossary

| Term | Meaning |
|------|---------|
| **Debounce** | Delay an action until after a quiet period (300ms of no typing). Like waiting for the microwave to stop beeping before you open it. |
| **`Interlocked.CompareExchange`** | Thread-safe way to check-and-set a flag. Prevents two treadmills from running at the same time. |
| **Dispatcher** | WPF's way of saying "hey, UI things must happen on the UI thread." Like a bouncer at a club — only lets UI code through the right door. |
| **`ObservableCollection`** | A list that screams "I CHANGED!" at the UI so the list refreshes. Screaming from the wrong thread causes a crash. |
| **Value-equality guard** | Checking `if (newValue != oldValue)` before firing events. Don't call 911 if the pizza is already on the table. |

---

## 🔍 Investigation Results

### Evidence A: `AvailableModels` thread-safety violation

```
📸 Log: "[01:48:46] CollectionView does not support changes to its
         SourceCollection from a thread different from the Dispatcher thread."
```

**Root cause chain:**

```
MainViewModel.SelectTab("Options"):177
└─ _ = Task.Run(async () ⇒ {                     ← thread‑pool thread
     await OptionsViewModel.RefreshModelsAsync()   ← still thread‑pool
     ...
     AvailableModels.Add(model.Id);                ← 💥 CRASH on non‑UI thread
   })
```

**Evidence at** `OptionsViewModel.cs:82,112` — `AvailableModels.Clear()` and `AvailableModels.Add()` inside `RefreshModelsAsync()`, which is called from `Task.Run` in `MainViewModel.cs:177`.

**Also called from** `OptionsView.xaml.cs:32,43` — `vm?.RefreshModelsAsync()` fires from the UI thread (safe) but it's a **duplicate call** that races with the one from `SelectTab`.

---

### Evidence B: Duplicate model refresh calls

```
📸 Log: "[01:48:45] Requesting model list from NVIDIA provider" ×3 at same second
```

**Three triggers, all at `01:48:45`:**

| Trigger | Code Location | Why It Fires |
|---------|--------------|--------------|
| 1️⃣ `SelectTab("Options")` | `MainViewModel.cs:181` | Intentional — refreshes list when Options opens |
| 2️⃣ `OptionsView_Loaded` | `OptionsView.xaml.cs:32,43` | Duplicate — Loaded event ALSO calls RefreshModelsAsync() |
| 3️⃣ `Config_PropertyChanged` | `OptionsViewModel.cs:51-53` | Filter matches `NvidiaApiKey` — PasswordBox population triggers this |

**The PasswordBox feedback loop** (`OptionsView.xaml.cs:36,46`):
```
ApiKeyBox.Password = vm.Config.NvidiaApiKey  ← triggers PasswordChanged
  → OnApiKeyPasswordChanged()
    → Config.NvidiaApiKey = ApiKeyBox.Password  ← writes same value back
      → PropertyChanged("NvidiaApiKey")
        → OptionsViewModel.Config_PropertyChanged()
          → RefreshModelsAsync()  ← 🔁 DUPLICATE #3
```

Since `AppConfig.NvidiaApiKey` setter has **no value-equality guard** (`AppConfig.cs:124`), every assignment fires `PropertyChanged` even when the value is identical.

---

### Evidence C: API key writes on every keystroke — no debounce

```
📸 Log: "[01:48:45] Config changed: NvidiaApiKey" ← once per character typed
```

**Evidence at** `OptionsView.xaml.cs:135`:
```csharp
viewModel.Config.NvidiaApiKey = ApiKeyBox.Password;  // fires EVERY keystroke
```

This triggers **every single time**:
1. `AppConfig.NvidiaApiKey` setter → `PropertyChanged` → unconditionally fires
2. `OptionsViewModel.Config_PropertyChanged` → `RefreshModelsAsync()` ← HTTP request
3. `NvidiaProvider.Config_PropertyChanged` → `InitializeClient()` ← recreate client
4. `MainViewModel` anonymous handler → `_config.Save()` ← disk I/O

Per typed character: **1 HTTP request + 1 client re-init + 1 file write**. Type 20 chars = 20 API calls. NVIDIA might rate-limit you faster than you can say "oops." 🐌

---

## 📋 Needs List

### Need A — Thread-safe model list update 🔒

| # | File | Line | Before | After |
|---|------|------|--------|-------|
| A1 | `OptionsViewModel.cs` | 80-119 | `RefreshModelsAsync()` runs on whatever thread calls it — crashes when called from `Task.Run` | Add `_refreshBusy` flag + marshal `AvailableModels` ops to UI dispatcher |

#### A1 — `_refreshBusy` guard (prevents concurrent refreshes)

```csharp
// Add field at class level
private int _refreshBusy;

// At top of RefreshModelsAsync():
if (Interlocked.CompareExchange(ref _refreshBusy, 1, 0) != 0)
{
    _consoleLogger?.LogInfo("Model refresh already in progress, skipping", LogSource.System);
    return;
}

// In finally block at end (wrap existing try-catch):
finally
{
    Interlocked.Exchange(ref _refreshBusy, 0);
}
```

#### A2 — Dispatcher marshal for AvailableModels ops

```csharp
// Replace AvailableModels.Clear() at line 82:
_ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => AvailableModels.Clear());

// Replace AvailableModels.Add(model.Id) at lines 111-113:
_ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() => AvailableModels.Add(model.Id));
```

---

### Need B — Eliminate duplicate model refreshes 🧹

| # | File | Line | Before | After |
|---|------|------|--------|-------|
| B1 | `OptionsView.xaml.cs` | 32,43 | Calls `vm?.RefreshModelsAsync()` in both branches of `Loaded` | Remove both calls — already triggered by `SelectTab` in `MainViewModel` |
| B2 | `OptionsViewModel.cs` | 51 | `Config_PropertyChanged` matches `NvidiaApiKey` → triggers model refresh | Remove `NvidiaApiKey` from filter (only `NvidiaModelSort` and `ProviderName`) |

---

### Need C — Debounce API key input ⏱️

| # | File | Line | Before | After |
|---|------|------|--------|-------|
| C1 | `OptionsView.xaml.cs` | 130-137 | `OnApiKeyPasswordChanged` writes to `Config.NvidiaApiKey` on every keystroke | Add `DispatcherTimer` — write to config only after 300ms of no typing |
| C2 | `OptionsView.xaml.cs` | constructor | No timer cleanup | Add `Unloaded` handler → stop timer |

---

### Need D — Defensive bonuses 🛡️

| # | File | Line | Before | After |
|---|------|------|--------|-------|
| D1 | `AppConfig.cs` | 124 | `_nvidiaApiKey = value; OnPropertyChanged();` unconditionally | Guard: `if (_nvidiaApiKey != value) { _nvidiaApiKey = value; OnPropertyChanged(); }` |
| D2 | `NvidiaProvider.cs` | 53 | `new Uri(baseUrl)` without null check | Guard: if `string.IsNullOrWhiteSpace(baseUrl)`, fall back to default |
| D3 | `NvidiaProvider.cs` | 55 | `_client.GetChatClient(model)` without null check | Guard: if `string.IsNullOrWhiteSpace(model)`, fall back to default |

---

## 🔬 Needs Investigation

### Need A — Thread Safety

**Calls `RefreshModelsAsync()` from:** `Task.Run` (thread-pool), `Loaded` event (UI thread), `Config_PropertyChanged` (caller's thread). Three different threads can enter the method at the same time.

**Without fix:** `ObservableCollection` throws `InvalidOperationException` when modified from a background thread. The model ComboBox will never populate.

**`Dispatcher.InvokeAsync()`** — asynchronous, returns immediately. Best choice for fire-and-forget UI updates from background threads. Uses `DispatcherPriority.Background` by default.

### Need B — Deduplication

**Three concurrent refresh calls** all hit the NVIDIA API at the same time. Wasted bandwidth, potential rate limiting, UI flicker.

**`_refreshBusy` flag** via `Interlocked.CompareExchange` is the simplest thread-safe guard. One-time check, no locking overhead, `finally` guarantees cleanup.

### Need C — Debounce

**DispatcherTimer** is the WPF-native way to schedule work on the UI thread after a delay. Lightweight, no threads created, tick runs on UI thread.

**300ms debounce interval** — standard for text input. Same debounce used in VS Code's settings search, search bars, etc.

### Need D — Defensive Guards

**Value-equality in AppConfig:** Single guard prevents the entire PropertyChanged cascade when no actual change occurred. Highest-leverage defensive change.

**Uri + model validation in NvidiaProvider:** Currently, empty values throw unhandled `UriFormatException` which propagates through `PropertyChanged` handlers and could crash the app.

---

## ⚖️ Adjustments

| Concern | Decision | Rationale |
|---------|----------|-----------|
| Remove `Task.Run` wrapping? | **No** — keep it. The intent is to not block the UI thread during HTTP calls. The fix is to marshal `AvailableModels` ops inside `RefreshModelsAsync()`. | The model list fetch is slow (100+ models); blocking the UI would freeze the Options tab. |
| Remove `NvidiaApiKey` from `Config_PropertyChanged`? | **Yes** — API key doesn't affect model list. Keystroke refreshes are a bug. | The `NvidiaProvider.Config_PropertyChanged` still handles real key changes (client re-init). Only the OptionsVM's model list refresh is removed. |
| Debounce vs throttle for API key? | **Debounce** — wait for user to stop typing before writing. | Debounce writes once: when the user pauses. More efficient for password fields. |
| Guard all AppConfig setters or just NvidiaApiKey? | **Just NvidiaApiKey** for now (scope of A+B+C). | Each additional guard adds PR complexity. Save the full audit for another session. |

---

## 🧩 Final Patch Plan

### File 1: `ViewModels/OptionsViewModel.cs`

Changes:
- Add `_refreshBusy` field (private int)
- Add Interlocked guard at top of `RefreshModelsAsync()` with early return
- Add `finally` block to reset `_refreshBusy`
- Marshal `AvailableModels.Clear()` and `AvailableModels.Add()` via `Dispatcher.InvokeAsync`
- Remove `NvidiaApiKey` from `Config_PropertyChanged` filter

### File 2: `Views/Options/OptionsView.xaml.cs`

Changes:
- Add `_debounceTimer` field (DispatcherTimer, 300ms)
- Wire timer tick in constructor
- Add `Unloaded` handler to stop timer
- Remove `vm?.RefreshModelsAsync()` from both branches of `OptionsView_Loaded`
- Replace direct config write in `OnApiKeyPasswordChanged` with timer restart

### File 3: `Models/Core/AppConfig.cs`

Changes:
- Add value-equality guard to `NvidiaApiKey` setter

### File 4: `Services/CLI/NvidiaProvider.cs`

Changes:
- Add empty-string guard for `baseUrl` in `InitializeClient` — fall back to default URL
- Add empty-string guard for `model` in `InitializeClient` — fall back to default model

---

## 📊 Stats

| Metric | Value |
|--------|-------|
| **Lines of code changed** | ~45 (15 new + 30 modified/deleted) |
| **Cups of coffee** | 2.5 ☕ |
| **Systems modified** | 4 files across 3 layers (ViewModel, View, Model, Service) |
| **Defensive principles applied** | 7 (null-checking, Interlocked, finally-cleanup, try-catch, value-guard, early-return, fallback-defaults) |
| **Bugs prevented** | 3 (`CollectionView` crash, cascade on keystroke, duplicate API calls) |
| **New fields** | 2 (`_refreshBusy`, `_debounceTimer`) |
| **Deleted code lines** | ~12 (duplicate `RefreshModelsAsync()` calls + dead `catch` blocks) |
