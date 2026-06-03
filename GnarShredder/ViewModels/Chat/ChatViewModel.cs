using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using GnarShredder.Models;
using GnarShredder.Models.Console;
using GnarShredder.Models.Core;
using GnarShredder.Services;
using GnarShredder.Services.CLI;
using GnarShredder.Services.Logging;
using GnarShredder.Services.Tools;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels.Chat;

/// <summary>
/// Main chat view model that handles AI conversations, tool execution, and user interactions.
/// Implements MVVM pattern with INotifyPropertyChanged and comprehensive error handling.
/// </summary>
/// <remarks>
/// Key features:
/// - AI conversation management with streaming support
/// - Tool call registration and result handling
/// - Event-based streaming with batch processing for UI performance
/// - Session management and auto-save functionality
/// - Error handling with user-friendly messages
/// - Tool call visibility and UI state management
/// </remarks>
public class ChatViewModel : ViewModelBase, IDisposable
{
    private readonly CliService _cliService;
    private readonly AppConfig _config;
    private readonly DynamicSystemPromptBuilder _promptBuilder;

    private readonly BackgroundTaskService _backgroundTaskService;
    private readonly HistoryService _historyService;
    private readonly ConsoleLogger _consoleLogger;
    private readonly Dictionary<string, ChatMessage> _pendingToolCalls = new();
    private readonly List<string> _eventBuffer = new();
    private readonly System.Windows.Threading.DispatcherTimer _batchTimer;

    private string _inputText = string.Empty;
    private bool _isProcessing;
    private bool _isSending;
    private object _processingContent = "🌀 Processing...";
    private CancellationTokenSource? _currentOperationCts;
    private string _currentSessionId = string.Empty;
    private Guid _currentSessionFileGuid = Guid.NewGuid();
    private int _totalTokens = 0;
    private double _totalCost = 0.0;

    public ObservableCollection<ChatMessage> ChatMessages { get; } = new();
    public ObservableCollection<ChatMessage> SystemMessages { get; } = new();

    public string InputText
    {
        get => _inputText;
        set => SetProperty(ref _inputText, value);
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        set => SetProperty(ref _isProcessing, value);
    }

    public object ProcessingContent
    {
        get => _processingContent;
        set => SetProperty(ref _processingContent, value);
    }

    public string CurrentSessionId
    {
        get => _currentSessionId;
        set => SetProperty(ref _currentSessionId, value);
    }

    public int TotalTokens
    {
        get => _totalTokens;
        set => SetProperty(ref _totalTokens, value);
    }

    public double TotalCost
    {
        get => _totalCost;
        set => SetProperty(ref _totalCost, value);
    }

    public string TokenDisplay => $"Tokens: {_totalTokens}/{400}k | Cost: ${_totalCost:F4}";

    // Public properties for XAML binding
    public AppConfig Config => _config;


    public ICommand SendMessageCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ClearChatCommand { get; }
    public ICommand CompactChatCommand { get; }

    public ChatViewModel(
        CliService cliService,
        AppConfig config,
        DynamicSystemPromptBuilder promptBuilder,
        BackgroundTaskService backgroundTaskService,
        HistoryService historyService,
        ConsoleLogger consoleLogger)
    {
        try
        {
            _cliService = cliService ?? throw new ArgumentNullException(nameof(cliService));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
            _backgroundTaskService = backgroundTaskService ?? throw new ArgumentNullException(nameof(backgroundTaskService));
            _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
            _consoleLogger = consoleLogger ?? throw new ArgumentNullException(nameof(consoleLogger));

            SendMessageCommand = new RelayCommand(SendMessage, () => !string.IsNullOrWhiteSpace(InputText) && !IsProcessing);
            CancelCommand = new RelayCommand(CancelOperation, () => IsProcessing);
            ClearChatCommand = new RelayCommand(ClearChat);
            CompactChatCommand = new RelayCommand(CompactChat, () => ChatMessages.Count >= 5);

            _batchTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(50)
            };
            _batchTimer.Tick += (s, e) => FlushEventBuffer();

            _consoleLogger.LogInfo("ChatViewModel initialized", LogSource.Chat);
        }
        catch (Exception ex)
        {
            consoleLogger?.LogError($"ChatViewModel constructor failed: {ex.Message}", LogSource.Chat, ex.StackTrace);
            throw;
        }
    }

    private async void SendMessage()
    {
        if (string.IsNullOrWhiteSpace(InputText))
        {
            return;
        }

        // Prevent double-send
        if (_isSending) return;
        _isSending = true;
        IsProcessing = true;

        // Cancel any in-flight operation
        _currentOperationCts?.Cancel();
        _currentOperationCts?.Dispose();
        var cts = _currentOperationCts = new CancellationTokenSource();

        var userMessage = new ChatMessage
        {
            Role = "User",
            Content = InputText
        };

        ChatMessages.Add(userMessage);
        InputText = string.Empty; // Clear input immediately
        _consoleLogger.LogInfo($"[SEND] User message: {userMessage.Content.Substring(0, Math.Min(100, userMessage.Content.Length))}", LogSource.Chat);

        try
        {
            // Build conversation history from non-streaming, non-error messages
            var history = ChatMessages
                .Where(m => !m.IsStreaming && !m.IsError && (!string.IsNullOrWhiteSpace(m.Content) || m.IsToolCall))
                .ToList();

            // Build system prompt for tool calling
            string? systemPrompt = null;
            if (_config.ToolsEnabled)
            {
                systemPrompt = _promptBuilder.Build(_config.CustomSystemPrompt, _config);
            }

            var response = await _cliService.ExecutePromptAsync(
                userMessage.Content,
                _config.ProjectDirectory,
                streamEvent =>
                {
                    lock (_eventBuffer)
                    {
                        _eventBuffer.Add(streamEvent);
                        if (!_batchTimer.IsEnabled)
                            _batchTimer.Start();
                    }
                },
                cts.Token,
                history,
                systemPrompt);


            if (response != null)
            {
                // Remove any streaming assistant messages to prevent duplication
                var streamingMessages = ChatMessages.Where(m => m.Role == "Assistant" && m.IsStreaming).ToList();
                foreach (var msg in streamingMessages)
                {
                    ChatMessages.Remove(msg);
                }

                // Defensive: find the last assistant message to update, or add new response if none exists
                var lastMessage = ChatMessages.LastOrDefault();
                if (lastMessage != null && lastMessage.Role == "Assistant")
                {
                    // Only overwrite content if it's not empty, to preserve tool call details
                    // This prevents empty responses from erasing useful tool information
                    if (!string.IsNullOrEmpty(response.Content))
                    {
                        _consoleLogger?.LogInfo($"[CHAT] Updating assistant message with content: {response.Content.Length} chars", LogSource.Chat);
                        lastMessage.Content = response.Content;
                    }
                    else
                    {
                        _consoleLogger?.LogInfo("[CHAT] Skipping content update - response content is empty", LogSource.Chat);
                    }
                    
                    // Update message state flags
                    lastMessage.IsStreaming = false;
                    lastMessage.IsError = response.IsError;
                    _consoleLogger?.LogInfo($"[CHAT] Assistant message updated - IsStreaming: {lastMessage.IsStreaming}, IsError: {lastMessage.IsError}", LogSource.Chat);
                }
                else
                {
                    _consoleLogger?.LogInfo($"[CHAT] Adding new response message: Role={response.Role}, ContentLength={response.Content?.Length ?? 0}", LogSource.Chat);
                    ChatMessages.Add(response);
                }

                // Update metadata from response
                if (!string.IsNullOrEmpty(response.SessionId))
                {
                    CurrentSessionId = response.SessionId;
                    {
                        _config.SessionId = response.SessionId;
                        _consoleLogger.LogInfo($"Updated session ID: {response.SessionId}", LogSource.Chat);
                    }
                }

                // Generate a local session ID if the API didn't provide one
                if (string.IsNullOrEmpty(_currentSessionId))
                {
                    var newId = Guid.NewGuid().ToString("N")[..8];
                    CurrentSessionId = newId;
                    _config.SessionId = newId;
                    _consoleLogger.LogInfo($"Generated local session ID: {newId}", LogSource.Chat);
                }

                _consoleLogger.LogInfo($"Response received ({response.TokenCount ?? 0} tokens): {response.Content.Substring(0, Math.Min(100, response.Content.Length))}...", LogSource.Chat);
                _consoleLogger.LogInfo($"[RECEIVE] AI response received ({response.Content.Length} chars)", LogSource.Chat);

                // Token updates handled by parsing CLI events

                OnPropertyChanged(nameof(ChatMessages));

                // Auto-save after each successful response
                SaveCurrentSession();
            }
        }
        catch (OperationCanceledException)
        {
            // User cancelled or timeout - show user-friendly message
            _consoleLogger.LogInfo("Operation cancelled", LogSource.Chat);
            var timeoutMessage = new ChatMessage
            {
                Role = "System",
                Content = "❌ Request timed out after 5 minutes or was cancelled. For complex queries with multiple tool calls, try breaking them into smaller parts.",
                IsError = true,
                Timestamp = DateTime.UtcNow
            };
            ChatMessages.Add(timeoutMessage);
            _consoleLogger.LogWarning("[CANCEL] Operation was cancelled or timed out", LogSource.Chat);
        }
        catch (Exception ex)
        {
            ChatMessages.Add(new ChatMessage { Role = "System", Content = ex.Message, IsError = true });
            _consoleLogger.LogWarning($"[API] {ex.Message}", LogSource.Chat);
        }
        finally
        {
            FlushEventBuffer();
            IsProcessing = false;
            _isSending = false;
            cts?.Dispose();
            if (ReferenceEquals(_currentOperationCts, cts))
            {
                _currentOperationCts = null;
            }
        }
    }

    private void FlushEventBuffer()
    {
        _batchTimer.Stop();
        List<string> batch;
        lock (_eventBuffer)
        {
            if (_eventBuffer.Count == 0) return;
            batch = new List<string>(_eventBuffer);
            _eventBuffer.Clear();
        }
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            foreach (var ev in batch)
                ProcessStreamEvent(ev);
            OnPropertyChanged(nameof(ChatMessages));
        });
    }

    private void CancelOperation()
    {
        _currentOperationCts?.Cancel();
    }

    public void RegisterToolCall(string toolCallId, ChatMessage toolMessage)
    {
        if (string.IsNullOrWhiteSpace(toolCallId))
            throw new ArgumentException("toolCallId cannot be null or whitespace", nameof(toolCallId));
        ArgumentNullException.ThrowIfNull(toolMessage);

        _pendingToolCalls[toolCallId] = toolMessage;
        _consoleLogger.LogInfo($"Tool call registered: {toolCallId} - {toolMessage.ToolName}", LogSource.Chat);
    }

    public void CompleteToolCall(string toolCallId, string result)
    {
        if (string.IsNullOrWhiteSpace(toolCallId)) throw new ArgumentException("toolCallId cannot be null or whitespace", nameof(toolCallId));

        if (_pendingToolCalls.TryGetValue(toolCallId, out var toolMessage))
        {
            toolMessage.ToolResult = result;
            toolMessage.ToolCompletedAt = DateTime.UtcNow;
            _consoleLogger.LogInfo($"Tool call completed: {toolCallId}", LogSource.Chat);
        }
        else
        {
            _consoleLogger.LogWarning($"Attempted to complete unknown tool call: {toolCallId}", LogSource.Chat);
        }
    }

    private void ProcessStreamEvent(string streamEvent)
    {
        if (string.IsNullOrWhiteSpace(streamEvent))
        {
            _consoleLogger.LogWarning("[STREAM] Received null or empty stream event", LogSource.Chat);
            return;
        }

        if (streamEvent.StartsWith("EVENT:"))
        {
            ProcessEvent(streamEvent);
        }
        else if (streamEvent.Contains("Error:") || streamEvent.Contains("[Error"))
        {
            ProcessError(streamEvent);
        }
        else
        {
            ProcessRegularMessage(streamEvent);
        }
    }

    private void ProcessError(string streamEvent)
    {
        var lastMessage = ChatMessages.LastOrDefault();
        if (lastMessage != null && lastMessage.IsStreaming)
        {
            lastMessage.Content = streamEvent;
            lastMessage.IsError = true;
            lastMessage.IsStreaming = false;
        }
        else
        {
            var errorMessage = new ChatMessage
            {
                Role = "System",
                Content = streamEvent,
                IsError = true
            };
            ChatMessages.Add(errorMessage);
        }

        _consoleLogger.LogError($"AI Error: {streamEvent}", LogSource.AI);
    }

    private void ProcessRegularMessage(string streamEvent)
    {
        var lastMessage = ChatMessages.LastOrDefault();
        if (lastMessage != null && lastMessage.Role == "Assistant" && lastMessage.IsStreaming)
        {
            lastMessage.Content += streamEvent;
        }
        else
        {
            var newMessage = new ChatMessage
            {
                Role = "Assistant",
                Content = streamEvent,
                IsStreaming = true
            };
            AttachCompletedToolCall(newMessage);
            ChatMessages.Add(newMessage);
        }
    }

    private void AttachCompletedToolCall(ChatMessage target)
    {
        var completed = _pendingToolCalls.Values
            .Where(p => !string.IsNullOrEmpty(p.ToolResult))
            .FirstOrDefault();
        if (completed != null)
        {
            target.IsToolCall = true;
            target.ToolName = completed.ToolName;
            target.ToolArguments = completed.ToolArguments;
            target.ToolResult = completed.ToolResult;
            target.ToolCallId = completed.ToolCallId;
            _pendingToolCalls.Remove(completed.ToolCallId!);
            _consoleLogger.LogInfo($"[TOOL] Attached completed tool call '{completed.ToolName}' to assistant message", LogSource.Chat);
        }
    }

    private void ProcessEvent(string streamEvent)
    {
        // Format: EVENT:type|data
        var parts = streamEvent.Split('|', 2);
        if (parts.Length < 2)
        {
            _consoleLogger.LogWarning($"Malformed event: {streamEvent}", LogSource.Chat);
            return;
        }

        var eventType = parts[0].Length >= 6 ? parts[0].Substring(6) : parts[0];
        var eventData = parts[1];

        switch (eventType)
        {
            case "message":
                // Already handled by ProcessRegularMessage for streaming
                // But we can log or ignore for now
                _consoleLogger.LogInfo($"[EVENT] Message event received", LogSource.Chat);
                break;

            case "tool_use":
                var toolParts = eventData.Split('|', 3);
                if (toolParts.Length >= 3)
                {
                    var toolName = toolParts[0];
                    var toolArgs = toolParts[1];
                    var toolId = toolParts[2];
                    var eventMessage = new ChatMessage
                    {
                        Role = "Assistant",
                        Content = $"⚙️ Tool: {toolName} | Params: {toolArgs} | ID: {toolId}",
                        IsToolCall = true,
                        ToolName = toolName,
                        ToolArguments = toolArgs,
                        ToolCallId = toolId
                    };
                    RegisterToolCall(toolId, eventMessage);
                }
                break;

            case "tool_result":
                var resultParts = eventData.Split('|', 3);
                if (resultParts.Length >= 3)
                {
                    var toolId = resultParts[1];
                    var toolResult = resultParts[2];
                    if (_pendingToolCalls.TryGetValue(toolId, out var pendingMsg))
                    {
                        pendingMsg.ToolResult = toolResult;
                        pendingMsg.ToolCompletedAt = DateTime.UtcNow;
                        _consoleLogger.LogInfo($"[EVENT] Tool result stored for '{resultParts[0]}' ({toolId})", LogSource.Chat);
                    }
                }
                break;

            case "error":
                var errorMessage = new ChatMessage
                {
                    Role = "System",
                    Content = $"❌ Error: {eventData}",
                    IsError = true
                };
                ChatMessages.Add(errorMessage);
                _consoleLogger.LogError($"[EVENT] Error event: {eventData}", LogSource.Chat);
                break;

            case "init":
                // Suppress session start messages - not using session resumption
                _consoleLogger.LogInfo($"[EVENT] Session started: {eventData}", LogSource.Chat);
                break;

            case "thinking":
                // Create thinking message as system message (no bubble styling)
                var thinkingMessage = new ChatMessage
                {
                    Role = "System",  // No bubble styling - stays visible
                    Content = $"💭 Thinking...\n{eventData}",
                    IsThinking = true,  // Custom flag for UI
                    Timestamp = DateTime.UtcNow
                };
                ChatMessages.Add(thinkingMessage);
                _consoleLogger.LogInfo($"[EVENT] Thinking event received", LogSource.Chat);
                break;

            case "result":
                // Parse token information from result events
                try
                {
                    var resultJson = JsonSerializer.Deserialize<JsonElement>(eventData);
                    if (resultJson.TryGetProperty("tokens", out var tokensElement))
                    {
                        var inputTokens = tokensElement.TryGetProperty("input", out var input) ? input.GetInt32() : 0;
                        var outputTokens = tokensElement.TryGetProperty("output", out var output) ? output.GetInt32() : 0;
                        var reasoningTokens = tokensElement.TryGetProperty("reasoning", out var reasoning) ? reasoning.GetInt32() : 0;

                        // Update total tokens (accumulate across session)
                        _totalTokens = inputTokens + outputTokens + reasoningTokens;

                        // Calculate cost (rough estimate: $0.0001 per token)
                        _totalCost = _totalTokens * 0.0001;

                        OnPropertyChanged(nameof(TokenDisplay));

                        _consoleLogger.LogInfo($"[EVENT] Tokens - Input: {inputTokens}, Output: {outputTokens}, Reasoning: {reasoningTokens}, Total: {_totalTokens}", LogSource.Chat);
                    }
                    else
                    {
                        _consoleLogger.LogInfo($"[EVENT] Session ended: {eventData} (no token data)", LogSource.Chat);
                    }
                }
                catch (JsonException ex)
                {
                    _consoleLogger.LogWarning($"[EVENT] Failed to parse token data from result event: {ex.Message}", LogSource.Chat);
                }
                break;

            default:
                var unknownMessage = new ChatMessage
                {
                    Role = "System",
                    Content = $"📝 Event: {eventType} - {eventData}",
                    IsToolCall = true
                };
                ChatMessages.Add(unknownMessage);
                _consoleLogger.LogInfo($"[EVENT] Unknown event type: {eventType} - {eventData}", LogSource.Chat);
                break;
        }

        _consoleLogger.LogInfo($"[EVENT] Processed event: {eventType}", LogSource.Chat);
    }

    private void SaveCurrentSession()
    {
        var session = new Models.ChatSession
        {
            Id = _currentSessionFileGuid,
            Title = $"Session {_currentSessionId}",
            Messages = new System.Collections.ObjectModel.ObservableCollection<Models.Core.ChatMessage>(ChatMessages),
            TokenCount = _totalTokens,
            Cost = _totalCost
        };
        _historyService.SaveChatSession(session);
        _consoleLogger.LogInfo($"[AUTO-SAVE] Session saved ({ChatMessages.Count} msgs)", LogSource.Chat);
    }

    private void ClearChat()
    {
        _consoleLogger.LogInfo("Clearing entire chat history", LogSource.Chat);
        SaveCurrentSession();

        DumpChatToFile();
        ChatMessages.Clear();
        _totalTokens = 0;
        _totalCost = 0.0;
        _currentSessionId = string.Empty;
        _currentSessionFileGuid = Guid.NewGuid();
        _config.SessionId = string.Empty;
        OnPropertyChanged(nameof(TokenDisplay));
        OnPropertyChanged(nameof(CurrentSessionId));
    }

    private async void CompactChat()
    {
        if (ChatMessages.Count < 5)
        {
            _consoleLogger.LogInfo("Not enough messages to compact (minimum 5 required)", LogSource.Chat);
            return;
        }

        _consoleLogger.LogInfo("Compacting chat history using AI summarization", LogSource.Chat);

        IsProcessing = true;

        try
        {
            // Build summary prompt
            var chatHistory = string.Join("\n\n",
                ChatMessages.Select(m => $"{m.Role}: {m.Content}"));

            var summaryPrompt = $@"Summarize this chat conversation, keeping only the essential context for the current task. Identify what the user is trying to accomplish and provide a concise summary:

{chatHistory}

Provide a summary in this format:
TASK: [current task description]
CONTEXT: [essential background]
RECENT: [last 2-3 exchanges]";

            var summary = await _cliService.ExecutePromptAsync(
                summaryPrompt,
                _config.ProjectDirectory,
                null,
                CancellationToken.None);

            // Dump before compacting
            DumpChatToFile();

            // Replace all messages with summary
            var oldCount = ChatMessages.Count;
            ChatMessages.Clear();

            ChatMessages.Add(new ChatMessage
            {
                Role = "System",
                Content = $"[Chat compacted from {oldCount} messages]\n\n{summary.Content}",
                Timestamp = DateTime.UtcNow
            });

            // Reset counters (since we compressed)
            _totalTokens = 0;
            _totalCost = 0.0;
            OnPropertyChanged(nameof(TokenDisplay));
        }
        catch (Exception ex)
        {
            _consoleLogger.LogError($"Error compacting chat: {ex.Message}", LogSource.Chat);
        }
        finally
        {
            IsProcessing = false;
        }
    }

    private void DumpChatToFile()
    {
        try
        {
            var fileName = $"chat-dump-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
            var filePath = Path.Combine(_config.ProjectDirectory, fileName);
            var content = string.Join("\n\n", ChatMessages.Select(m => $"[{m.Timestamp:O}] {m.Role}: {m.Content}"));
            File.WriteAllText(filePath, content);
            _consoleLogger.LogInfo($"Chat exported to {filePath}", LogSource.Chat);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chat export failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _currentOperationCts?.Cancel();
        _currentOperationCts?.Dispose();
    }
}
