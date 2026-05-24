# Research Overview – Migration to NVIDIA OpenAI‑compatible API

## Subject
Migration of GnarShredder from Opencode & Gemini CLI‑based AI integration to direct HTTP calls against NVIDIA’s OpenAI‑compatible endpoint (model `openai/gpt-oss-120b`).

## Date
2026‑03‑07

## Purpose
Provide a consolidated research base for the architectural changes, code‑level modifications, and best‑practice guidance required to:
1. Replace CLI‑based providers with an `NvidiaProvider` using the OpenAI .NET SDK.
2. Securely manage the NVIDIA API key via environment variables / user‑secrets.
3. Refactor configuration handling to use the .NET configuration system.
4. Update UI (WPF) to reflect the new settings.
5. Clean up obsolete code and follow modern .NET patterns.

---

## Systems & Modified Files
| System | Modified / Added Files |
|--------|------------------------|
| **Configuration Management** | `Models/Core/AppConfig.cs`, new `.env` placeholder, `README.md` (config section) |
| **OpenAI .NET SDK Integration** | New `Services/CLI/NvidiaProvider.cs`, `GnarShredder.csproj` (NuGet reference), possibly `Program.cs` for DI |
| **Streaming Response Handling** | `NvidiaProvider.cs` (streaming implementation), `ChatViewModel.cs` (event handling) |
| **UI Options Refactor (WPF MVVM)** | `Views/Options/OptionsView.xaml`, `Views/Options/OptionsView.xaml.cs`, `ViewModels/OptionsViewModel.cs` |
| **CLI Service Refactor** | `Services/CLI/CliService.cs` (simplified), `MainViewModel.cs` (removal of DualCliManager), delete `GeminiCliProvider.cs`, `OpencodeCliProvider.cs`, `DualCliManager.cs` |
| **Code Cleanup / Best Practices** | Removal of dead code, updates to `README.md`, documentation files under `Docs/` |

---

## Glossary
- **ICliProvider** – Interface abstracting AI request execution.
- **NvidiaProvider** – New implementation using OpenAI .NET SDK against NVIDIA endpoint.
- **Streaming** – Incremental delivery of partial model outputs via Server‑Sent Events.
- **Env‑var** – Environment variable, used here to store `NVIDIA_API_KEY`.
- **User‑Secrets** – Development‑time secret storage for .NET projects.
- **MVVM** – Model‑View‑ViewModel pattern used by WPF.

---

## FAQ
**Q:** Why remove Opencode & Gemini CLI?\
**A:** They rely on external binaries, increase install friction, and limit portability. Direct API calls simplify deployment and enable richer features (e.g., streaming tool calls).

**Q:** How is the API key secured?\
**A:** Use environment variables (`NVIDIA_API_KEY`) or .NET User‑Secrets in development. Never commit the key to source control.

**Q:** Will existing chat history be affected?\
**A:** No – `ChatMessage` model remains unchanged; only the provider implementation differs.

---

## Research Findings
### 1. Configuration Management
- Use `ConfigurationBuilder` with `AddJsonFile`, `AddEnvironmentVariables`, and optionally `AddUserSecrets` (see *configuration.md*).\
- Environment variables override JSON; double‑underscore (`__`) maps to hierarchical keys.
- Store API keys in env‑vars or user‑secrets, never in `appsettings.json`.

### 2. OpenAI .NET SDK Usage
- Add NuGet package `OpenAI` (latest).\
- Instantiate client with custom endpoint and API key (`OpenAIClientOptions`).\
- Use `ChatClient.CompleteChatStreamingAsync` for streaming (see *openai_sdk.md*).
- Leverage `ChatTool` helpers for future tool‑use extensions.

### 3. Streaming Implementation
- The SDK returns `IAsyncEnumerable<StreamingChatCompletionUpdate>`; iterate with `await foreach` to receive partial text events.
- Map each `ContentUpdate` to UI updates via the existing `onStreamEvent` callback.
- Handle cancellation via `CancellationToken` and configure timeout (`CliTimeoutSeconds`).

### 4. WPF MVVM Refactor
- Bind UI fields to ViewModel properties (`NvidiaApiKey`, `NvidiaBaseUrl`, `NvidiaModel`).\
- Remove code‑behind executable pickers; replace with text boxes.
- Follow MVVM guidelines: ViewModel is testable, no direct `MessageBox` calls.

### 5. CLI Service Refactor
- Keep `CliService` as a thin wrapper around `ICliProvider`; remove path validation and dual‑CLI logic.
- New `NvidiaProvider` implements `ExecuteAsync` using HTTP rather than `Process.Start`.

### 6. Code Cleanup & Best Practices
- Eliminate dead files (`GeminiCliProvider.cs`, `OpencodeCliProvider.cs`, `DualCliManager.cs`).\
- Run static analysis (e.g., SonarQube, Roslyn analyzers) to catch unused usings.
- Apply `HttpClient` best practices: single instance, `IHttpClientFactory`, proper disposal.

---

## Top 9 Takeaways (What it would take)
1. **Add the OpenAI NuGet package** and update the project file.
2. **Create `NvidiaProvider`** implementing `ICliProvider` with streaming support.
3. **Refactor `AppConfig`** to include `NvidiaApiKey`, `NvidiaBaseUrl`, and `NvidiaModel`; deprecate CLI‑specific fields.
4. **Introduce a `.env` placeholder** and update README with instructions for setting the key.
5. **Update the Options UI** to expose the new fields and bind them via MVVM.
6. **Simplify `CliService`** to delegate directly to the injected provider.
7. **Remove obsolete provider files** and clean up any references in `MainViewModel` and elsewhere.
8. **Apply secure secret handling** (env‑vars/user‑secrets) per the configuration research.
9. **Run comprehensive testing** (unit tests for `NvidiaProvider`, UI integration tests) to verify functional parity.

---

*All referenced resources are stored under `docs/research/` for easy review.*
