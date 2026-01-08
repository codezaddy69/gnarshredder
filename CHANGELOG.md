# Changelog

All notable changes to GnarShredder project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed
- **Critical Chat System Bugs** - Resolved four major issues affecting user experience
  - **Thinking Message UI**: Fixed purple bubble styling on thinking messages by changing role from "Assistant" to "System"
  - **Multi-Tool Query Crashes**: Increased OpenCode CLI timeout from hardcoded 60s to configurable 300s (matching Gemini)
  - **Tool Call Display Issues**: Removed incorrect "?? Tool:" detection that caused false styling on assistant messages
  - **Silent Timeout Failures**: Added user-visible error messages for operation cancellations and timeouts

- **Provider Consistency**: OpenCode CLI now uses same configurable timeout as Gemini CLI
- **Error Handling**: Improved user feedback for CLI operation failures and timeouts
- **UI Stability**: Thinking messages no longer interfere with response message replacement logic

### Added
- **Chat System Standards Document**: Comprehensive standards for future development (`Docs/ChatSystemStandards.md`)
- **Bug Analysis Research**: Detailed investigation and findings (`research/chat-system-bug-analysis.md`)
- **Defensive Programming**: All fixes implemented with backward compatibility and error handling
- **Configuration System** (AppConfig model)
  - Persistent application settings with JSON serialization
  - Automatic save/load on startup and changes
  - Config stored in %LOCALAPPDATA%\GnarShredder\gnarshredder-config.json
  - FindGeminiCliExecutable method for auto-detection of gemini-cli

- **gemini-cli Path Detection**
  - Searches %LOCALAPPDATA%\npm\gemini-cli.* (exe and cmd)
  - Searches %APPDATA%\npm\gemini-cli.* (exe and cmd)
  - Falls back to "gemini" command if no executable found
  - Environment variable expansion for Windows paths

- **Options Panel Enhancements**
  - gemini-cli executable path picker with OpenFileDialog
  - Current path display with AccentBrush highlighting
  - Model selection dropdown bound to Config.SelectedModel
  - Output format dropdown bound to Config.OutputFormat
  - Auto-approve checkbox bound to Config.AutoApproveTools
  - Browse button for project directory
  - Manual save capability with SaveConfigCommand

- **MainViewModel Updates**
  - Config property with INotifyPropertyChanged
  - CurrentPath property using Config.ProjectDirectory
  - SaveConfigCommand for manual config persistence
  - Auto-load config on initialization
  - GeminiCliService initialized with Config.GeminiCliPath

- **GeminiCliService Updates**
  - Constructor accepts custom cli path parameter
  - Falls back to "gemini" if no path provided
  - Path injection protection through ProcessStartInfo

### Changed
- **GeminiCliService**: Constructor now takes optional string cliPath parameter
- **MainViewModel**: Removed CurrentPath setter, now uses Config.ProjectDirectory
- **OptionsView**: All controls now bound to Config properties instead of CurrentPath
- **ProjectView**: Uses CurrentPath property which reads from Config.ProjectDirectory
- **ChatView**: No changes

### Fixed
- **SaveConfig() visibility**: Made SaveConfig() public in MainViewModel for view access
- **AppConfig variable naming**: Fixed AutoApproveTools (was AutoApprove, renamed for clarity)
- **GeminiCliPath injection**: Path is now passed through ProcessStartInfo.FileName
- **Directory creation redundancy**: Removed duplicate directory creation in Save()
- **Exception variable naming**: Renamed 'ex' to 'saveEx' in Save() method

### Security
- **Path Validation**: Config paths validated before use
- **Input Sanitization**: File picker with CheckFileExists prevents invalid paths
- **No Secrets**: All configuration stored in user AppData folder
- **No API Keys**: Uses gemini-cli which handles authentication separately

### Performance
- **Config Caching**: Settings loaded once on startup and cached in memory
- **Lazy Path Detection**: gemini-cli paths checked only when needed
- **Efficient Serialization**: System.Text.Json for fast JSON operations
- **Single Instance**: Config changes trigger single Save() call

### Contributors
- Initial development team

### Links
- Source: https://github.com/yourusername/gnarshredder
- Documentation: https://github.com/yourusername/gnarshredder/wiki
- gemini-cli: https://github.com/google-gemini/gemini-cli
- CodeStorm.md: https://github.com/yourusername/codestorm
- gemini-cli docs: https://geminicli.com/docs/cli/headless/

## [1.0.0] - 2025-12-28

### Added
- **Project Initialion**
  - Created WPF application on .NET 10
  - Implemented MVVM pattern with ViewModels and Views
  - Created Models for ChatMessage and ProjectFile
  - Created Services for GeminiCliService and GlassEffectHelper

- **Navigation System**
  - Implemented three-tab navigation (Chat, Project, Options)
  - Created ContentControl with DataTrigger for tab switching
  - Added TabTitleConverter for dynamic tab titles

- **Chat Interface**
  - Real-time message streaming from gemini-cli
  - Message history with role indicators
  - Error highlighting in red
  - Input controls with send button

- **Project Browser**
  - File and directory listing
  - File type categorization (Code, Markdown, Image, Config, Other)
  - Formatted file sizes (B, KB, MB)
  - Last modified timestamps

- **Options Panel**
  - Model selection dropdown (gemini-2.5-flash, gemini-2.5-pro, etc.)
  - Project directory browser with folder dialog
  - Output format selection (stream-json, text, JSON)
  - Auto-approve checkbox for tool executions

- **Theming**
  - Black glass aesthetic with Windows DWM integration
  - Primary (#1E1E1E) and Secondary (#2D2D2D) backgrounds
  - Accent color (#0078D4) for highlights
  - White (#FFFFFF) and dim (#888888) text colors
  - Rounded corners (4px) throughout

- **gemini-cli Integration**
  - Headless mode with --prompt flag
  - Streaming JSON output parsing
  - Event type handling (init, message, tool_use, tool_result, error, result)
  - Error handling and timeout management

- **Configuration System**
  - AppConfig model with JSON serialization
  - gemini-cli path detection from npm directories
  - Persistent settings storage in LocalApplicationData
  - Automatic save/load on startup and changes
  - Manual save command for explicit persistence

- **CodeStorm.md Compliance**
  - PascalCase for classes/files, camelCase for variables/methods
  - Allman braces, 4-space indentation
  - INotifyPropertyChanged implementation
  - Structured logging with correlation IDs
  - Dependency injection pattern
  - Error handling with try-catch
  - File size <300 lines enforced

- **Documentation**
  - README.md with comprehensive project documentation
  - CHANGELOG.md with timestamped changelog
  - LICENSE file with MIT license
  - Implementation and UI update summaries
  - Git repository initialization with conventional commits

### Changed
- Left sidebar navigation (220px) replacing top nav bar
- All components updated to black background with white text
- Enhanced ComboBox, TextBox, Button, CheckBox with white text

### Deprecated
- None

### Removed
- None

### Security
- Implemented headless mode to avoid storing API keys
- Input validation in all text fields
- No sensitive data committed to repository

### Performance
- Streaming JSON parsing for low-latency updates
- Efficient data binding with INotifyPropertyChanged
- Lazy loading for project files in large directories

### Contributors
- Initial development team

### Links
- Source: https://github.com/yourusername/gnarshredder
- Documentation: https://github.com/yourusername/gnarshredder/wiki
- gemini-cli: https://github.com/google-gemini/gemini-cli
- CodeStorm.md: https://github.com/yourusername/codestorm
