# Streaming Chat Completions with OpenAI .NET SDK

**Sources**:
1. OpenAI .NET SDK README – *Streaming chat completions* (https://github.com/openai/openai-dotnet#streaming-chat-completions)
2. OpenAI .NET SDK example `ChatCompletionStreaming.cs` (https://github.com/openai/openai-dotnet/blob/main/examples/ChatCompletionStreaming.cs)
3. Official OpenAI API reference – *Streaming* section (https://platform.openai.com/docs/api-reference/chat/create?lang=csharp#stream)

**Summary**
- Call `chatClient.CompleteChatStreamingAsync(messages, options)` which returns `IAsyncEnumerable<StreamingChatCompletionUpdate>`.
- Each `StreamingChatCompletionUpdate` contains `ContentUpdate` with a list of `ChatMessageContentPart` objects; for text you read `ContentUpdate[0].Text`.
- The SDK automatically handles SSE (Server‑Sent Events) parsing.
- Update UI incrementally by appending the partial text to a buffer and raising a UI event.
- Remember to set `options.Stream = true` or use the dedicated streaming method.
- Errors while streaming raise `OpenAIException`; implement retry logic with exponential back‑off.
