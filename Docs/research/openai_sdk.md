# OpenAI .NET SDK (OpenAI‑compatible) – Usage & Best Practices

**Sources**:
1. OpenAI .NET SDK – GitHub README (https://github.com/openai/openai-dotnet)
2. OpenAI .NET SDK – *Streaming chat completions* example (excerpt from README showing `CompleteChatStreamingAsync` usage).
3. OpenAI .NET SDK – *Custom base URL & API key* section (shows constructing `OpenAIClient` with `OpenAIClientOptions` and `ApiKeyCredential`).

**Key points**
- Add the NuGet package `OpenAI` (latest version) to the project.
- Create a client with a custom endpoint for NVIDIA:
  ```csharp
  var client = new OpenAIClient(
      new ApiKeyCredential(Environment.GetEnvironmentVariable("NVIDIA_API_KEY")),
      new OpenAIClientOptions { Endpoint = new Uri("https://integrate.api.nvidia.com/v1") });
  ```
- Use the `ChatClient` (or `OpenAIClient.GetChatClient`) with the desired model (`"openai/gpt-oss-120b"`).
- For streaming responses, call `CompleteChatStreamingAsync` and iterate the async collection:
  ```csharp
  await foreach (var update in chatClient.CompleteChatStreamingAsync(messages))
  {
      // update.ContentUpdate contains partial text
  }
  ```
- Handle `ChatTool` events via `ChatTool.CreateFunctionTool` if tool usage is needed (the SDK provides parsing helpers).
- Dispose the client or reuse a singleton via DI for efficiency.
- Follow the SDK’s error handling guidelines – catch `OpenAIException`, implement retries for transient HTTP errors.
