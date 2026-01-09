using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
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
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels.Chat;

public class ChatViewModel : ViewModelBase
{
    private readonly CliService _cliService;
    private readonly AppConfig _config;
    private readonly DualCliManager _dualCliManager;
    private readonly BackgroundTaskService _backgroundTaskService;
    private readonly HistoryService _historyService;
    private readonly ConsoleLogger _consoleLogger;
    private readonly Dictionary<string, ChatMessage> _pendingToolCalls = new();

    private string _inputText = string.Empty;
    private bool _isProcessing;
    private object _processingContent = "🌀 Processing...";
    private CancellationTokenSource? _currentOperationCts;
    private string _currentSessionId = string.Empty;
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
    public DualCliManager DualCliManager => _dualCliManager;

    public ICommand SendMessageCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ClearChatCommand { get; }
    public ICommand CompactChatCommand { get; }

    public ChatViewModel(
        CliService cliService,
        AppConfig config,
        DualCliManager dualCliManager,
        BackgroundTaskService backgroundTaskService,
        HistoryService historyService,
        ConsoleLogger consoleLogger)
    {
        _cliService = cliService;
        _config = config;
        _dualCliManager = dualCliManager;
        _backgroundTaskService = backgroundTaskService;
        _historyService = historyService;
        _consoleLogger = consoleLogger;

        SendMessageCommand = new RelayCommand(SendMessage, () => !string.IsNullOrWhiteSpace(InputText) && !IsProcessing);
        CancelCommand = new RelayCommand(CancelOperation, () => IsProcessing);
        ClearChatCommand = new RelayCommand(ClearChat);
        CompactChatCommand = new RelayCommand(CompactChat, () => ChatMessages.Count >= 5);

        _config.PropertyChanged += OnConfigPropertyChanged;
    }

    private async void SendMessage()
    {
        if (string.IsNullOrWhiteSpace(InputText))
        {
            return;
        }

        // Cancel any in-flight operation
        _currentOperationCts?.Cancel();
        _currentOperationCts?.Dispose();
        _currentOperationCts = new CancellationTokenSource();


        var userMessage = new ChatMessage
        {
            Role = "User",
            Content = InputText
        };

        ChatMessages.Add(userMessage);
        InputText = string.Empty; // Clear input immediately
        System.Console.WriteLine($"[{DateTime.Now:O}] [Session: {_config.SessionId}] [Engine: {_config.SelectedEngine}] [Model: {_dualCliManager.ActiveModel}] [Tokens: {_totalTokens}] [Cost: {_totalCost:C}] User Message: {userMessage.Content}");

        try
        {

            var response = await _cliService.ExecutePromptAsync(
                userMessage.Content,
                _config.ProjectDirectory,
                streamEvent =>
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        ProcessStreamEvent(streamEvent);
                        OnPropertyChanged(nameof(ChatMessages));
                    });
                },
                _currentOperationCts.Token);


            if (response != null)
            {
                // Remove any streaming assistant messages to prevent duplication
                var streamingMessages = ChatMessages.Where(m => m.Role == "Assistant" && m.IsStreaming).ToList();
                foreach (var msg in streamingMessages)
                {
                    ChatMessages.Remove(msg);
                }

                var lastMessage = ChatMessages.LastOrDefault();
                if (lastMessage != null && lastMessage.Role == "Assistant")
                {
                    lastMessage.Content = response.Content;
                    lastMessage.IsStreaming = false;
                    lastMessage.IsError = response.IsError;
                    // Tool calls are handled as separate messages, no need to detect here

                }
                else
                {
                    // Tool calls are handled as separate messages, no need to detect here
                    ChatMessages.Add(response);

                }

                // Update metadata from response
                if (!string.IsNullOrEmpty(response.SessionId))
                {
                    CurrentSessionId = response.SessionId;
                    if (_dualCliManager.IsGeminiActive)
                    {
                        _config.CurrentGeminiSessionId = response.SessionId;
                        _consoleLogger.LogInfo($"Updated Gemini session ID: {response.SessionId}", LogSource.Chat);
                    }
                    else
                    {
                        _config.SessionId = response.SessionId;
                        _consoleLogger.LogInfo($"Updated OpenCode session ID: {response.SessionId}", LogSource.Chat);
                    }
                }

                System.Console.WriteLine($"[{DateTime.Now:O}] [Session: {_config.SessionId}] [Engine: {_config.SelectedEngine}] [Model: {_dualCliManager.ActiveModel}] [Tokens: {response.TokenCount ?? 0}] [Cost: {response.Cost ?? 0:C}] Response: {response.Content.Substring(0, Math.Min(100, response.Content.Length))}...");

                // Token updates handled by parsing CLI events

                OnPropertyChanged(nameof(ChatMessages));

            }
        }
        catch (OperationCanceledException)
        {
            // User cancelled or timeout - show user-friendly message
            AppConfig.Log("Operation cancelled");
            var timeoutMessage = new ChatMessage
            {
                Role = "System",
                Content = "❌ Request timed out after 5 minutes or was cancelled. For complex queries with multiple tool calls, try breaking them into smaller parts.",
                IsError = true,
                Timestamp = DateTime.UtcNow
            };
            ChatMessages.Add(timeoutMessage);
        }
        catch (Exception ex)
        {

            var errorMessage = $"Error: {ex.Message}";
            ChatMessages.Add(new ChatMessage { Role = "System", Content = errorMessage });
            System.Console.WriteLine($"[{DateTime.Now:O}] [Session: {_config.SessionId}] [Engine: {_config.SelectedEngine}] [Model: {_dualCliManager.ActiveModel}] ERROR: {ex.Message} (Stack: {ex.StackTrace})");
            _consoleLogger.LogError($"Error sending message: {ex.Message}", LogSource.Chat, ex.StackTrace);
        }
        finally
        {
            IsProcessing = false;
            _currentOperationCts?.Dispose();
            _currentOperationCts = null;
        }
    }

    private void CancelOperation()
    {
        _currentOperationCts?.Cancel();
    }

    public void RegisterToolCall(string toolCallId, ChatMessage toolMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);
        ArgumentNullException.ThrowIfNull(toolMessage);

        _pendingToolCalls[toolCallId] = toolMessage;
        _consoleLogger.LogInfo($"Tool call registered: {toolCallId} - {toolMessage.ToolName}", LogSource.Chat);
    }

    public void CompleteToolCall(string toolCallId, string result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolCallId);

        if (_pendingToolCalls.TryGetValue(toolCallId, out var toolMessage))
        {
            toolMessage.ToolResult = result;
            toolMessage.ToolCompletedAt = DateTime.UtcNow;
            _pendingToolCalls.Remove(toolCallId);
            _consoleLogger.LogInfo($"Tool call completed: {toolCallId}", LogSource.Chat);
        }
        else
        {
            _consoleLogger.LogWarning($"Attempted to complete unknown tool call: {toolCallId}", LogSource.Chat);
        }
    }

    private void ProcessStreamEvent(string streamEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(streamEvent);

        if (streamEvent.StartsWith("EVENT:"))
        {
            ProcessEvent(streamEvent);
        }
        else if (streamEvent.StartsWith("⚙️ Tool:"))
        {
            ProcessToolCall(streamEvent);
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

    private void ProcessToolCall(string streamEvent)
    {
        // Expected format: "⚙️ Tool: {name}|{arguments}|{id}"
        var parts = streamEvent.Split('|', 3);
        if (parts.Length < 2)
        {
            _consoleLogger.LogWarning($"Malformed tool call: {streamEvent}", LogSource.Chat);
            return;
        }

        var toolName = parts[0].Replace("⚙️ Tool: ", "").Trim();
        var arguments = parts[1].Trim();
        var toolCallId = parts.Length > 2 ? parts[2].Trim() : Guid.NewGuid().ToString();

        // Validate JSON arguments
        if (!IsValidJson(arguments))
        {
            _consoleLogger.LogWarning($"Invalid tool arguments JSON: {arguments}", LogSource.Chat);
            arguments = "{}";
        }

        // Always create separate tool call messages
        var toolMessage = new ChatMessage
        {
            Role = "System",
            Content = $"⚙️ Tool: {toolName} | Params: {arguments} | ID: {toolCallId}",
            IsToolCall = true,
            ToolName = toolName,
            ToolArguments = arguments,
            ToolCallId = toolCallId
        };
        ChatMessages.Add(toolMessage);

        RegisterToolCall(toolCallId, ChatMessages.Last());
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
            ChatMessages.Add(newMessage);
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

        var eventType = parts[0].Substring(6); // Remove "EVENT:"
        var eventData = parts[1];

        switch (eventType)
        {
            case "message":
                // Already handled by ProcessRegularMessage for streaming
                // But we can log or ignore for now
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
                        Role = "System",
                        Content = $"⚙️ Tool: {toolName} | Params: {toolArgs} | ID: {toolId}",
                        IsToolCall = true,
                        ToolName = toolName,
                        ToolArguments = toolArgs,
                        ToolCallId = toolId
                    };
                    ChatMessages.Add(eventMessage);
                }
                break;

            case "tool_result":
                // Suppress tool completion messages completely
                _consoleLogger.LogInfo($"Tool completed: {eventData}", LogSource.Chat);
                break;

            case "error":
                var errorMessage = new ChatMessage
                {
                    Role = "System",
                    Content = $"❌ Error: {eventData}",
                    IsError = true
                };
                ChatMessages.Add(errorMessage);
                break;

            case "init":
                // Suppress session start messages - not using session resumption
                _consoleLogger.LogInfo($"Session started: {eventData}", LogSource.Chat);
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
                    }
                }
                catch (JsonException ex)
                {
                    _consoleLogger.LogWarning($"Failed to parse token data from result event: {ex.Message}", LogSource.Chat);
                }
                _consoleLogger.LogInfo($"Session ended: {eventData}", LogSource.Chat);
                break;

            default:
                var unknownMessage = new ChatMessage
                {
                    Role = "System",
                    Content = $"📝 Event: {eventType} - {eventData}",
                    IsToolCall = true
                };
                ChatMessages.Add(unknownMessage);
                break;
        }

        _consoleLogger.LogInfo($"Processed event: {eventType}", LogSource.Chat);
    }

    private static bool IsValidJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            JsonDocument.Parse(json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ClearChat()
    {
        var result = System.Windows.MessageBox.Show(
            "Clear entire chat history? (Chat will be dumped to file first)",
            "Confirm Clear",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result == System.Windows.MessageBoxResult.Yes)
        {
            // Save to history
            var session = new Models.ChatSession
            {
                Title = $"Session {_currentSessionId}",
                Messages = new System.Collections.ObjectModel.ObservableCollection<Models.Core.ChatMessage>(ChatMessages),
                TokenCount = _totalTokens,
                Cost = _totalCost
            };
            _historyService.SaveChatSession(session);

            DumpChatToFile();
            ChatMessages.Clear();
            _totalTokens = 0;
            _totalCost = 0.0;
            _currentSessionId = string.Empty;
            _config.CurrentGeminiSessionId = string.Empty; // End session on clear
            OnPropertyChanged(nameof(TokenDisplay));
            OnPropertyChanged(nameof(CurrentSessionId));
        }
    }

    private async void CompactChat()
    {
        if (ChatMessages.Count < 5)
        {
            System.Windows.MessageBox.Show("Not enough messages to compact (minimum 5 required).", "Cannot Compact", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            return;
        }

        var result = System.Windows.MessageBox.Show(
            "Compact chat history using AI summarization? This will replace all messages with a summary.",
            "Confirm Compact",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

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
            System.Windows.MessageBox.Show($"Error compacting chat: {ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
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
            System.Console.WriteLine($"[{DateTime.Now:O}] Chat dumped to {filePath}");
        }
        catch
        {
            // Error handled silently
        }
    }

    private void OnConfigPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppConfig.SessionId))
        {
            _cliService.SessionId = _config.SessionId;
        }
    }
}
