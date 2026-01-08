# GnarShredder Chat System Standards & Future Development Guide

## Overview

This document establishes standards for the GnarShredder chat system following the bug fixes and architectural improvements. It defines how the system should work, development standards, and guidelines for future enhancements.

## 1. System Architecture Standards

### 1.1 MVVM Pattern Compliance

**ViewModels MUST:**
- Inherit from `ViewModelBase` for consistent `INotifyPropertyChanged` implementation
- Use `ObservableCollection<T>` for collections that update UI
- Implement proper property change notifications
- Use `RelayCommand` for all user interactions
- Handle async operations with proper cancellation tokens

**Views MUST:**
- Use data binding exclusively (no code-behind logic)
- Implement `DataTemplate` for complex data types
- Use `DataTrigger` and `Style` for conditional styling
- Support keyboard navigation and accessibility
- Handle UI state changes reactively

**Models MUST:**
- Be immutable where possible (use `readonly` and `init` properties)
- Implement `INotifyPropertyChanged` only when UI binding is required
- Use records for data transfer objects
- Include XML documentation for public APIs

### 1.2 Service Layer Standards

**CLI Providers MUST:**
- Implement `ICliProvider` interface consistently
- Use configurable timeouts from `AppConfig`
- Handle JSON streaming events uniformly
- Provide proper error messages and logging
- Support session continuity and cancellation

**Business Services MUST:**
- Be stateless where possible
- Use dependency injection for testability
- Handle exceptions gracefully with user feedback
- Provide comprehensive logging
- Support async operations with cancellation

### 1.3 Event Flow Standards

**Standard Event Sequence:**
```
User Input → ViewModel.SendMessage() → Service.ExecuteAsync()
    ↓
CLI Process Start (Configurable Timeout)
    ↓
step_start Event → System Thinking Message (No Bubble)
    ↓
tool_use Events → System Tool Messages (Separate)
    ↓
text Events → Assistant Streaming Message (Purple Bubble)
    ↓
Process Complete → Final Content Update
```

**Event Processing Rules:**
- Thinking messages: `Role = "System"`, `IsThinking = true`
- Tool calls: `Role = "System"`, `IsToolCall = true`
- AI responses: `Role = "Assistant"`, streaming to final
- Errors: `Role = "System"`, `IsError = true`

## 2. UI/UX Standards

### 2.1 Message Display Standards

**Message Types & Styling:**

| Message Type | Role | Visual Style | Behavior |
|-------------|------|-------------|----------|
| User Input | `"User"` | Blue bubble, left-aligned | Static |
| AI Response | `"Assistant"` | Purple bubble, right-aligned | Streaming → Final |
| Thinking | `"System"` | Transparent, center-aligned | Expandable, stays visible |
| Tool Call | `"System"` | Transparent, center-aligned | Expandable, shows details |
| Error | `"System"` | Red background, center-aligned | Expandable, shows stack trace |

**Animation Standards:**
- Messages fade in over 0.5 seconds
- Streaming cursor blinks during generation
- Tool calls highlight briefly when completed
- Status indicators animate smoothly

### 2.2 Error Handling Standards

**User-Visible Errors:**
- Timeout/cancellation: Clear message with retry suggestion
- CLI failures: Show stderr with actionable guidance
- Network issues: Retry button with status indicator
- Invalid input: Inline validation with helpful hints

**Error Message Format:**
```
❌ [Category]: Brief description
Details: [Specific error]
Suggestion: [What user should do]
```

**Logging Standards:**
- All errors logged with full context
- User actions tracked for debugging
- Performance metrics collected
- Session data preserved for analysis

### 2.3 Performance Standards

**Timeout Configuration:**
- Default: 300 seconds (5 minutes)
- Minimum: 30 seconds
- Maximum: 1800 seconds (30 minutes)
- Configurable per provider

**Response Time Targets:**
- Simple queries: < 5 seconds
- Multi-tool queries: < 60 seconds
- UI responsiveness: < 100ms for local actions
- Startup time: < 3 seconds

## 3. Code Quality Standards

### 3.1 Naming Conventions

**C# Standards:**
```csharp
// Classes
public class ChatViewModel : ViewModelBase

// Properties
public string InputText { get; set; }
public bool IsProcessing { get; set; }

// Methods
public async Task SendMessageAsync()
private void ProcessStreamEvent(string event)

// Events
public event EventHandler<MessageReceivedEventArgs> MessageReceived;

// Constants
private const int DEFAULT_TIMEOUT_SECONDS = 300;
```

**XAML Standards:**
```xaml
<!-- Element Names -->
<TextBox x:Name="InputTextBox" />

<!-- Property Names -->
<Text="{Binding InputText, UpdateSourceTrigger=PropertyChanged}" />

<!-- Style Names -->
<Style x:Key="ChatMessageStyle" TargetType="Border">
```

### 3.2 Error Handling Standards

**Exception Handling:**
```csharp
try
{
    await ExecuteOperationAsync();
}
catch (OperationCanceledException)
{
    // User cancellation - show friendly message
    ShowUserMessage("Operation cancelled by user.");
}
catch (TimeoutException ex)
{
    // Timeout - show specific guidance
    ShowUserMessage($"Request timed out after {timeout}s. Try simplifying your query.");
}
catch (CliException ex)
{
    // CLI error - show stderr
    ShowUserMessage($"CLI Error: {ex.Message}");
}
catch (Exception ex)
{
    // Unexpected error - log and show generic message
    _logger.LogError("Unexpected error", LogSource.App, ex.ToString());
    ShowUserMessage("An unexpected error occurred. Check logs for details.");
}
```

**Validation Standards:**
```csharp
// Guard clauses at method entry
ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
ArgumentNullException.ThrowIfNull(cancellationToken);

// Input validation with user feedback
if (string.IsNullOrWhiteSpace(input))
{
    ShowValidationError("Input cannot be empty");
    return;
}
```

### 3.3 Async/Await Standards

**Async Method Patterns:**
```csharp
// Async void only for event handlers
private async void SendMessageButton_Click(object sender, RoutedEventArgs e)

// Async Task for all other async methods
public async Task<ChatMessage> SendMessageAsync(string prompt)

// Proper cancellation support
public async Task ExecuteAsync(CancellationToken cancellationToken)
{
    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
        cancellationToken, _internalCts.Token);

    await _cliProvider.ExecuteAsync(prompt, linkedCts.Token);
}
```

### 3.4 Testing Standards

**Unit Test Structure:**
```csharp
[TestClass]
public class ChatViewModelTests
{
    [TestMethod]
    public async Task SendMessageAsync_WithValidInput_CreatesUserMessage()
    {
        // Arrange
        var vm = CreateTestViewModel();

        // Act
        await vm.SendMessageAsync("Hello");

        // Assert
        Assert.AreEqual(1, vm.ChatMessages.Count);
        Assert.AreEqual("User", vm.ChatMessages[0].Role);
        Assert.AreEqual("Hello", vm.ChatMessages[0].Content);
    }
}
```

**Integration Test Coverage:**
- CLI provider communication
- JSON event parsing
- UI state synchronization
- Error condition handling
- Performance under load

## 4. CLI Integration Standards

### 4.1 Provider Interface Standards

**ICliProvider Contract:**
```csharp
public interface ICliProvider
{
    string SessionId { get; set; }

    Task<ChatMessage> ExecuteAsync(
        string prompt,
        string? workingDirectory,
        Action<string>? onStreamEvent,
        CancellationToken cancellationToken,
        ConsoleLogger logger);
}
```

**Provider Implementation Requirements:**
- Handle all standard event types
- Provide consistent error formatting
- Support session resumption
- Include cost/token metadata
- Handle process lifecycle properly

### 4.2 Event Processing Standards

**Event Handler Responsibilities:**
```csharp
private void ProcessStreamEvent(string streamEvent)
{
    // Route to appropriate handler
    if (streamEvent.StartsWith("EVENT:"))
        ProcessEvent(streamEvent);
    else if (streamEvent.StartsWith("⚙️ Tool:"))
        ProcessToolCall(streamEvent);
    else if (streamEvent.Contains("Error"))
        ProcessError(streamEvent);
    else
        ProcessRegularMessage(streamEvent);
}
```

**Event Format Standards:**
- JSON events: `{"type": "eventType", "part": {...}}`
- Tool calls: `⚙️ Tool: {name}|{args}|{id}`
- Errors: Include context and recovery suggestions
- Metadata: Cost, tokens, session IDs included

### 4.3 Session Management Standards

**Session Continuity:**
- Session IDs maintained across requests
- Provider switching preserves session when possible
- Session cleanup on application exit
- Session recovery from crashes

**State Synchronization:**
- UI state reflects CLI state
- Processing indicators accurate
- Token/cost counters updated in real-time
- Status bar shows current provider/model

## 5. Future Development Guidelines

### 5.1 Feature Addition Process

**Before Adding Features:**
1. **Document Requirements**: Create detailed spec in `plans/` folder
2. **Impact Analysis**: Assess effects on existing event flow
3. **Prototype**: Test with minimal implementation
4. **Standards Compliance**: Ensure adherence to this document

**Feature Implementation Checklist:**
- [ ] Follows MVVM pattern
- [ ] Includes comprehensive error handling
- [ ] Provides user feedback for all operations
- [ ] Includes unit and integration tests
- [ ] Updates documentation
- [ ] Maintains performance standards

### 5.2 Architecture Evolution

**Modular Design Principles:**
- Services remain focused on single responsibilities
- New features implemented as separate services
- UI components reusable across features
- Configuration centralized in AppConfig

**Scalability Considerations:**
- Async operations support cancellation
- Memory usage monitored and optimized
- UI remains responsive during long operations
- Background processing for heavy tasks

### 5.3 Maintenance Standards

**Code Review Requirements:**
- All changes reviewed by another developer
- Compliance with this standards document
- Performance impact assessed
- Security implications reviewed

**Documentation Updates:**
- Code changes include XML documentation
- Architecture changes update this document
- User-facing changes update README
- Breaking changes clearly communicated

### 5.4 Performance Monitoring

**Metrics to Track:**
- Response time percentiles
- Error rates by operation type
- Memory usage patterns
- UI thread blocking incidents

**Performance Budgets:**
- Startup: < 3 seconds
- Simple query: < 5 seconds
- Complex query: < 60 seconds
- Memory usage: < 200MB steady state

## 6. Migration Guide

### From Current (Buggy) System

**Immediate Fixes Required:**
1. Change thinking message role to "System"
2. Update OpenCode timeout to use config
3. Remove incorrect tool call detection
4. Add user-visible error messages

**Gradual Improvements:**
1. Implement comprehensive logging
2. Add performance monitoring
3. Create integration test suite
4. Document all edge cases

### Provider-Specific Considerations

**OpenCode CLI:**
- Supports thinking events (step_start)
- Sequential tool processing
- Full result output per tool call

**Gemini CLI:**
- No thinking events
- May support parallel tool execution
- Different JSON event structure

**Future Providers:**
- Must implement ICliProvider
- Should support configurable timeouts
- Need to handle event routing properly

## 7. Quality Assurance Standards

### 7.1 Testing Pyramid

**Unit Tests (80%):**
- ViewModel logic and state management
- Service layer business rules
- Model validation and serialization
- Utility function correctness

**Integration Tests (15%):**
- CLI provider communication
- Event processing pipelines
- UI state synchronization
- Error handling flows

**End-to-End Tests (5%):**
- Complete user workflows
- Performance under realistic load
- Cross-provider compatibility

### 7.2 Code Quality Gates

**Pre-Commit Checks:**
- All tests pass
- Code analysis clean (no warnings)
- StyleCop compliance
- XML documentation complete

**Pre-Release Checks:**
- Performance benchmarks met
- Memory leak testing passed
- Accessibility compliance verified
- Internationalization support confirmed

## Conclusion

This standards document ensures the GnarShredder chat system remains maintainable, performant, and user-friendly as it evolves. All future development must comply with these standards to prevent regression of the recently fixed critical bugs.

**Key Principles:**
- User experience comes first
- Code quality enables velocity
- Architecture supports evolution
- Testing ensures reliability
- Documentation enables collaboration

Violations of these standards require explicit approval and documentation of trade-offs.