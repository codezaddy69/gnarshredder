# GnarShredder

A modern WPF UI for dual-CLI (Gemini + OpenCode) with black glass aesthetics, built on .NET 10.

![Version](https://img.shields.io/badge/version-1.0.1-blue.svg)
![Framework](https://img.shields.io/badge/.NET-10.0-purple.svg)
![License](https://img.shields.io/badge/license-MIT-green.svg)

## Overview

GnarShredder provides a polished graphical interface for Google's gemini-cli and OpenCode CLI, featuring a modern black glass aesthetic with icon-based navigation. It enables seamless interaction with AI-powered development assistance through a rich chat interface, project file browsing, and comprehensive configuration options for both tools.

## Features

### Navigation
- **Left Sidebar Navigation**: 220px sidebar with emoji icons for intuitive navigation
- **Icon-Based Menu**: 💬 Chat, 📁 Project, ⚙️ Options, 📋 History, ⭐ Favorites, 🔍 Search
- **Active Tab Highlighting**: Visual indication of current tab with accent border
- **Hover Effects**: Interactive feedback on all navigation items

### Chat Interface
- **Real-Time Streaming**: Live updates using gemini-cli's stream-json format
- **Message History**: Persistent chat with role indicators (User, Assistant, System)
- **Error Highlighting**: Red highlighting for system errors
- **Input Controls**: Polished text input with send button and processing states

### Project Browser
- **Current Directory Display**: Shows active project path
- **File Navigation**: Browse and view project files with type-based categorization
- **File Metadata**: Display name, size, type, and last modified timestamp
- **Type Categories**: Code, Markdown, Image, Config, and Other files

### Options Panel
- **Dual-CLI Settings**: Separate tabs for Gemini and OpenCode configurations
- **Model Selection**: Choose from gemini-2.5-flash, gemini-2.5-pro, gemini-3.0-flash, gemini-3.0-flash-exp
- **Project Directory**: Browse and select project folders
- **Output Format**: Configure stream-json (recommended), text, or JSON output
- **Auto-Approve**: Toggle automatic tool execution approval
- **About Section**: Application version and information

### Theme
- **Black Glass Aesthetic**: Modern dark theme with glass effects
- **Consistent White Text**: High contrast for readability
- **Accent Colors**: Blue (#0078D4) for highlights and active states
- **Rounded Corners**: Modern 4px border radius throughout

### Recent Fixes (v1.0.1)
- **Thinking Message UI**: Fixed purple bubble styling on thinking messages - now display as system messages
- **Multi-Tool Query Stability**: Increased CLI timeout from 60s to 300s to prevent crashes on complex queries
- **Tool Call Display**: Removed false styling issues with assistant messages containing tool-related text
- **Error Handling**: Added user-visible error messages for operation timeouts and cancellations
- **Provider Consistency**: Both Gemini and OpenCode CLI now use the same configurable timeout settings

## Requirements

- .NET 10.0 or later
- gemini-cli installed globally
  ```bash
  npm install -g @google/gemini-cli
  ```
- opencode-cli installed (optional, auto-detected)
  ```bash
  npm install -g @opencode/cli
  ```
- Windows 10/11 with DWM composition enabled

## Architecture

### MVVM Pattern
- **Models**: Data structures (`ChatMessage`, `ProjectFile`)
- **ViewModels**: Business logic and state (`MainViewModel`, `RelayCommand`, `ValueConverters`)
- **Views**: User interface (`ChatView`, `ProjectView`, `OptionsView`, `MainWindow`)
- **Services**: External integration (`GeminiCliService`, `GlassEffectHelper`)

### Components

#### Models
- **ChatMessage**: Represents chat messages with role, content, timestamp, and error handling
- **ProjectFile**: Represents project files with metadata (name, size, type, last modified)

#### ViewModels
- **MainViewModel**: Main application state management with chat messages, project files, and commands
- **RelayCommand**: ICommand implementation for MVVM pattern
- **ValueConverters**: Value converters for UI bindings (BoolToBrush, InverseBool, TabTitle)

#### Views
- **ChatView**: Chat interface with message history and input controls
- **ProjectView**: Project file browser with type categorization
- **OptionsView**: Settings panel for gemini-cli configuration
- **MainWindow**: Main application window with left sidebar navigation

#### Services
- **GeminiCliService**: Headless gemini-cli integration with streaming JSON support
  - Parses JSON events: `init`, `message`, `tool_use`, `tool_result`, `error`, `result`
  - Real-time streaming with callback support
  - Error handling and timeout management
- **DualCliManager**: Runtime CLI switching and path management
  - Active CLI state management
  - Path validation and auto-detection
  - Context switching between Gemini and OpenCode
- **Custom Tools**: Stub implementations for AI tool calls
  - Located in `tools/` directory as individual C# files
  - Configured in `~/.gemini/settings.json` for Gemini CLI
  - Executed with `dotnet run`; logs tool firings to console; returns dummy results
  - Future: Compile to .exe files for better performance

#### Helpers
- **GlassEffectHelper**: Windows DWM glass effect implementation
  - Extends frame into client area
  - Applies transparent background with fallback

## Usage

### Installation

1. **Clone the repository**:
   ```bash
   git clone https://github.com/yourusername/gnarshredder.git
   cd gnarshredder/GnarShredder
   ```

2. **Restore dependencies**:
   ```bash
   dotnet restore
   ```

3. **Build the project**:
   ```bash
   dotnet build
   ```

4. **Run the application**:
   ```bash
   dotnet run
   ```

### Configuration

1. **Open GnarShredder**: Launch application (configuration auto-loads from saved settings)
2. **Navigate to Options**: Click on ⚙️ Options button in sidebar
3. **Configure Gemini CLI**: Select Gemini tab
    - Auto-detects gemini-cli from npm directories (%LOCALAPPDATA%\npm\ and %APPDATA%\npm)
    - Use Browse to manually select executable
    - Falls back to "npx @google/gemini-cli" if not found
4. **Configure OpenCode CLI**: Select OpenCode tab
    - Auto-detects opencode-cli from Program Files or PATH
    - Use Browse to manually select executable
    - Falls back to "npx @opencode/cli" if not found
5. **Select Model**: Choose your preferred Gemini model from the dropdown
    - gemini-2.5-flash (default, fastest)
    - gemini-2.5-pro (most capable)
    - gemini-3.0-flash (newest model)
    - gemini-3.0-flash-exp (experimental)
6. **Set Project Directory**: Click Browse to select your project folder
7. **Configure Output**: Select stream-json for real-time updates
    - Text output: Plain text responses (non-streaming)
    - JSON output: Full JSON response with metadata
8. **Enable Auto-Approve**: Check to automatically approve tool executions
9. **Save Automatically**: All options save automatically when changed

**Configuration File**:
- Location: `%LOCALAPPDATA%\GnarShredder\gnarshredder-config.json`
- Auto-saves on every property change
- Auto-loads on application start
- Manual save button also available in Options panel
- JSON format for easy editing and backup

**gemini-cli Documentation Reference**:
- Headless mode: `gemini --prompt "your query"` or `gemini -p "your query"`
- Streaming output: `gemini --prompt "query" --output-format stream-json`
- Model selection: `gemini --prompt "query" -m gemini-3.0-flash`
- Working directory: `gemini --prompt "query" --include-directories src,docs`
- Custom tools: Configured in `~/.gemini/settings.json`
- Full documentation: https://geminicli.com/docs/cli/headless/

**Custom Tools Setup**:
- Tools are defined in `tools/` directory as C# files (stubs for now)
- Configured in `~/.gemini/settings.json` under `tools.custom`
- Each tool runs with `dotnet run`, logs firings to console, and returns dummy results
- Future: Compile to .exe files for production use

### Chatting with gemini-cli

1. **Navigate to Chat**: Click the 💬 Chat button in the sidebar
2. **Type Your Prompt**: Enter your message in the input field
3. **Send Message**: Click Send or press Enter
4. **View Response**: Watch real-time streaming updates in the chat window
5. **Interact with Tools**: See tool usage events (search, file edits, etc.)

### Browsing Project Files

1. **Navigate to Project**: Click the 📁 Project button in the sidebar
2. **View Files**: Browse your project structure
3. **See Metadata**: View file types, sizes, and modification dates
4. **Change Directory**: Navigate to Options to select a different folder

## Integration with gemini-cli

### Headless Mode
- Uses `--prompt` flag for non-interactive mode
- `--output-format stream-json` for real-time event streaming
- Parses JSON events for messages, tool usage, and errors
- Supports custom working directories for project context

### Event Types Handled
- **init**: Session initialization with model selection
- **message**: User prompts and assistant responses
- **tool_use**: Tool call requests with parameters
- **tool_result**: Tool execution results (success/error)
- **error**: Non-fatal errors and warnings
- **result**: Final session outcome with aggregated statistics

### JSON Output Format
```json
{
  "type": "message",
  "role": "assistant",
  "content": "Here's your code...",
  "timestamp": "2025-12-28T12:00:00.000Z"
}
```

## Development

### Building

```bash
dotnet build
```

### Running

```bash
dotnet run
```

### Publishing

For portable one-install deployment:
```bash
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

This creates a single .exe file with all dependencies, portable config in installation directory.

### Running Tests

```bash
dotnet test
```

## CodeStorm.md Compliance

This project follows the CodeStorm.md development framework:

- **MVVM-Ready Architecture**: ViewModels for UI logic, data binding, StaticResource for resources
- **Security Practices**: No API keys committed, input validation
- **Testing Conventions**: Unit tests for logic, integration for APIs, naming [MethodName]_[Scenario]_[Result]
- **PascalCase for classes/files**, camelCase for variables/methods, Allman braces, 4-space indentation
- **Comprehensive Comments**: Files start with function list/descs, major blocks commented
- **File Size <300 Lines**: All files split appropriately

## Contributing

Contributions are welcome! Please follow these guidelines:

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit your changes (`git commit -m 'feat: Add some AmazingFeature'`)
4. Push to the branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

## Code of Conduct

Please read and follow our [Code of Conduct](CODE_OF_CONDUCT.md).

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## Acknowledgments

- **gemini-cli**: Google's Gemini CLI for AI-powered development
- **CodeStorm.md**: Autonomous AI-Driven Development Framework
- **WPF**: Windows Presentation Foundation for modern UI development

## Changelog

See [CHANGELOG.md](CHANGELOG.md) for a detailed history of changes.

## Support

For issues, questions, or contributions, please visit our [GitHub repository](https://github.com/yourusername/gnarshredder).


## Breakdown of Architecture
The GnarShredder application follows a layered architecture, primarily based on the Model-View-ViewModel (MVVM) pattern, which is common for WPF applications. Here's a breakdown of its layers:

1.  **Presentation Layer (View)**
    *   **Components**: `Views` directory
 (e.g., `ChatView.xaml`, `ConsoleView.xaml`, `OptionsView.xaml`, `ProjectView.xaml`), `MainWindow.xaml`, `App.xaml`, `Resources/Styles.xaml`, and `Helpers/GlassEffectHelper.cs`.
    *   **Responsibility**: This
 layer is responsible for the user interface. It defines how the application looks and presents information to the user. XAML files define the visual structure and controls, while code-behind files contain minimal UI-specific logic (e.g., event handlers that directly relate to UI elements, though most interaction logic is delegated to the ViewModel). It binds
 to data and commands exposed by the ViewModel.

2.  **Presentation Abstraction Layer (ViewModel)**
    *   **Components**: `ViewModels` directory (e.g., `MainViewModel.cs`, `RelayCommand.cs`, `ValueConverters.cs`).
    *   **Responsibility**: This
 layer acts as an intermediary between the View and the Model/Service layers. ViewModels expose data (properties) and operations (commands) that the View can bind to. They contain the presentation logic, transform Model data for display in the View, and handle user interactions without directly manipulating UI elements. `MainViewModel.cs` is a
 central component here, orchestrating data flow and service calls.

3.  **Business Logic / Data Layer (Model)**
    *   **Components**: `Models` directory (e.g., `AppConfig.cs`, `ChatMessage.cs`, `ConsoleLogEntry.cs`, `ProjectFile.cs`).

    *   **Responsibility**: This layer represents the core data structures and business rules of the application. These are plain C# objects (POCOs) that hold application data and may contain validation or domain-specific logic. They are independent of the UI and how data is presented. `AppConfig` specifically
 manages the application's settings.

4.  **Service / Infrastructure Layer**
    *   **Components**: `Services` directory (e.g., `CliService.cs`, `DualCliManager.cs`, `GeminiCliProvider.cs`, `OpencodeCliProvider.cs`, `ICliProvider.
cs`, `BackgroundShellManager.cs`, `ConsoleLogger.cs`).
    *   **Responsibility**: This layer provides functionalities that interact with external systems or handle cross-cutting concerns necessary for the application's operation.
        *   **CLI Interaction**: `ICliProvider`, `GeminiCliProvider`,
 `OpencodeCliProvider`, `DualCliManager`, `CliService` are responsible for communicating with command-line interface tools, likely including AI models (like Gemini) or other internal CLI utilities.
        *   **Shell Management**: `BackgroundShellManager` handles the execution of shell commands and processes their output asynchronously.
        
*   **Logging**: `ConsoleLogger` manages the logging of messages within the application's integrated console view.

5.  **Application Entry Point / Startup Layer**
    *   **Components**: `App.xaml.cs`, `Startup/StartupCoordinator.cs`.
    *   **Responsibility**: This layer is
 responsible for the application's initialization and lifecycle management. `App.xaml.cs` handles the initial startup event, while `StartupCoordinator.cs` performs critical setup tasks such as loading configuration, displaying startup progress, and ensuring the application is ready before the main window is shown.

## Roadmap

- [ ] Replace emoji icons with SVG icons
- [ ] Add keyboard shortcuts for navigation
- [ ] Implement message history and search
- [ ] Add project file drag-and-drop
- [ ] Implement collapsible navigation sections
- [ ] Add tooltips for navigation items
- [ ] Create favorites system for prompts
- [ ] Add export/import chat history
- [ ] Implement theming engine for multiple color schemes
- [ ] Add plugin system for custom integrations
