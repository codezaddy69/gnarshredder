# Refactoring CLI Execution → Direct HTTP Calls

**Sources**:
1. Microsoft Docs – *HttpClient best practices* (https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines)
2. OWASP – *Secure Use of Environment Variables* (https://owasp.org/www-project-cheat-sheets/cheatsheets/Environment_Variables_Cheat_Sheet.html)
3. Blog – *Replacing Process.Start with HttpClient in .NET* by Stephen Cleary (https://stephencleary.com/2022/05/01/replacing-process-start-with-httpclient/)

**Take‑aways**
- Prefer a **single, long‑lived `HttpClient`** (or `IHttpClientFactory`) to avoid socket exhaustion.
- Use **cancellation tokens** for request time‑outs; respect the app’s `CliTimeoutSeconds` setting.
- Map CLI‑specific options (model, temperature, stream) to request JSON payloads defined by the OpenAI-compatible API.
- Centralise error handling: inspect HTTP status codes, retry transient failures (5xx) with exponential back‑off.
- Log request/response metadata (but never log the raw API key). Use the existing `ConsoleLogger`.
- Keep the former `ICliProvider` contract; implement it with an `HttpClient`‑based provider (`NvidiaProvider`).
- For streaming, use `HttpCompletionOption.ResponseHeadersRead` and read the response as a stream, parsing SSE lines into JSON events.
