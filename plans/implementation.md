# 🌊 GnarShredder Image Gen Rewrite — Implementation Plan

## Plan Summary

Fix the Image Gen tab to:
1. **Fetch authoritative model list from NVIDIA API** on tab open (like chat models)
2. **Auto-detect API protocol** per model (OpenAI-compatible vs NVCF)
3. **Clean up console logging** — max 3 rich lines per event, no meta-spam
4. **Surfer-themed names** for new/rewritten methods

---

## Viz Tree Visualization

```
🏄 User → ImageGen tab
  ├── DawnPatrol_RefreshModelsAsync()
  │   ├── GET /v1/models via OpenAIClient
  │   ├── SussOut_IsImageGenModel() filter
  │   └── Merge + dispatch to UI ObservableCollection
  │
  └── Pipeline_Generate()
      ├── Shred_GenerateOpenAICompatible()
      │   └── POST {baseUrl}/images/generations
      ├── Shred_GenerateNVCFBFL()
      │   └── POST https://ai.api.nvidia.com/v1/genai/black-forest-labs/{model}
      └── Shred_GenerateNVCFStability()
          └── POST https://ai.api.nvidia.com/v1/genai/stabilityai/{model}
```

## Files Involved

```
GnarShredder/
├── ViewModels/
│   ├── ImageGen/
│   │   └── ImageGenViewModel.cs       ← 17 changes (primary target)
│   └── MainViewModel.cs               ← +6 lines (tab refresh trigger)
└── plans/
    └── implementation.md              ← this file
```

## Systems Involved

```
ImageGenViewModel     — Core logic: generate, cancel, refresh, log
MainViewModel         — Tab switching → triggers refresh
OptionsViewModel      — Pattern reference for model refresh
AppConfig             — Config properties (unchanged)
ConsoleLogger         — Logging (unchanged API, cleaner calls)
NVIDIA APIs           — Model list + image gen endpoints
```

## Glossary

| Term | Meaning |
|---|---|
| **OpenAI-compatible** | `POST /v1/images/generations` — uses `model`, `prompt`, `n`, `width/height` |
| **NVCF** | NVIDIA Cloud Functions — per-model endpoint at `https://ai.api.nvidia.com/v1/genai/{vendor}/{model}` |
| **BFL** | Black Forest Labs — FLUX models |
| **Pipeline** | Surfer name for `Generate()` — riding the perfect wave |
| **Dawn Patrol** | Surfer name for refresh — checking conditions early |
| **Suss Out** | Surfer lingo for figure out / analyze |
| **Wipeout** | Cancel — when you eat it |
| **Beach Log** | Console logging — recording the session |
| **Shred** | Process — tearing it up |
| **Trim** | Adjust — finding the right line |
| **Washout** | Clear — washed out set |
| **Guesstimate** | Estimate — surf conditions guesstimation |

## Investigation Results

**OptionsViewModel model refresh** (pattern reference):
- `Interlocked.CompareExchange` guard against concurrent refresh
- Uses `OpenAIClient.GetOpenAIModelClient().GetModelsAsync()`
- Returns typed `OpenAIModel` objects with `Id`, `OwnedBy`, `CreatedAt`
- Dispatches UI updates via `Application.Current.Dispatcher.InvokeAsync`

**ImageGenViewModel current state:**
- `ImageGenModels` = hardcoded `List<ImageGenModelOption>` (6 entries, 3 invalid)
- `Generate()` always hits `{baseUrl}/images/generations` — 404s for unsupported models
- Response parsed as `data[].b64_json` only
- `DebugLog()` writes 15+ noisy lines per generation to `gshred-imggen-debug.log`

**MainViewModel tab switch:**
- `SelectTab()` already dispatches async refresh tasks per tab (Options, History)
- Pattern: `_ = Task.Run(async () => { await vm.RefreshAsync(); })`

**NVCF endpoint formats (per NVIDIA docs):**
- BFL models: `{ prompt, width, height, cfg_scale, mode, samples, seed, steps }`
- Stability models: `{ prompt, aspect_ratio, cfg_scale, mode, model, negative_prompt, output_format, seed, steps }`
- Response format undocumented — fallback parser tries 3 formats

## Needs List

### File: `ImageGenViewModel.cs` — 17 changes

| # | Change | Type | Surfer Name |
|---|---|---|---|
| 1 | Add `ImageGenProtocol` enum | New | — |
| 2 | Add `Protocol` to `ImageGenModelOption` | Modify | — |
| 3 | `ImageGenModels` → `ObservableCollection` | Modify | — |
| 4 | Add `_refreshBusy` field | New | — |
| 5 | Add async model refresh | New | `DawnPatrol_RefreshModelsAsync` |
| 6 | Add image-gen filter | New | `SussOut_IsImageGenModel` |
| 7 | Add display-name formatter | New | `WaxUp_FormatModelName` |
| 8 | Rework `Generate()` → protocol switch | Rewrite | `Pipeline_Generate` |
| 9 | Add OpenAI-compatible generator | New | `Shred_GenerateOpenAICompatible` |
| 10 | Add BFL-NVCF generator | New | `Shred_GenerateNVCFBFL` |
| 11 | Add Stability-NVCF generator | New | `Shred_GenerateNVCFStability` |
| 12 | Add unified response parser | New | `Shred_ParseImageResponse` |
| 13 | Rename `CancelGeneration` | Rename | `Wipeout_CancelGeneration` |
| 14 | Clean up `DebugLog` callers | Cleanup | `BeachLog_Debug` |
| 15 | Consolidate logging to ≤3 lines/event | Cleanup | — |
| 16 | Update constructor | Modify | — |
| 17 | Update command references | Modify | — |

### File: `MainViewModel.cs` — 1 change (+6 lines)

| # | Change | Type |
|---|---|---|
| 1 | Add ImageGen refresh in `SelectTab()` | Add |

## Needs Investigation

| Need | Risk | Notes |
|---|---|---|
| `ImageGenProtocol` enum | None | Pure data type |
| `ObservableCollection` swap | None | Interface-compatible with XAML `ItemsSource` |
| Model refresh via `OpenAIClient` | Low | Follows established `OptionsViewModel` pattern exactly |
| NVCF response parsing | Medium | Docs don't show response schema — fallback chain handles it |
| `Pipeline_Generate` routing | Low | Wraps existing logic; new branches are additive |
| Per-protocol generators | Medium | Body formats per docs; may need adjustment on first test |
| Logging cleanup | None | Reduces output volume, same API |
| Surfer renames | None | Internal-only; public `ICommand` wrappers unchanged |

## Adjustments

- `flux.2-klein-4b` listed **once** under OpenAI-compatible (NVCF variant redundant)
- NVCF models use **hardcoded** `https://ai.api.nvidia.com/v1/genai/...` URLs (ignore user base URL config)
- No new `AppConfig` properties needed
- Generate/Cancel `ICommand` wrappers unchanged — only internal method names change

## Final Patch Plan

```
EDIT ImageGenViewModel.cs:
  1.  Add ImageGenProtocol enum (before class)
  2.  Add Protocol to ImageGenModelOption
  3.  ImageGenModels → ObservableCollection<ImageGenModelOption>
  4.  Add _refreshBusy field
  5.  Add DawnPatrol_RefreshModelsAsync()
  6.  Add SussOut_IsImageGenModel()
  7.  Add WaxUp_FormatModelName()
  8.  Pipeline_Generate() → switch on protocol → delegate
  9.  Add Shred_GenerateOpenAICompatible()
  10. Add Shred_GenerateNVCFBFL()
  11. Add Shred_GenerateNVCFStability()
  12. Add Shred_ParseImageResponse()
  13. Wipeout_CancelGeneration() rename
  14. BeachLog_Debug() name + cleanup callers
  15. Consolidate logging in all generate methods
  16. Constructor: ObservableCollection init + 7 fallback models + new method names
  17. Command references: new method names

EDIT MainViewModel.cs:
  1.  Add ImageGen tab refresh block in SelectTab() after History (+6 lines)
```

## Stats

| Metric | Value |
|---|---|
| Lines of code | ~250 added, ~80 modified, ~30 removed |
| Cups of coffee | 2 ☕☕ |
| Systems modified | 2 |
