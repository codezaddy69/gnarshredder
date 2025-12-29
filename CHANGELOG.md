# Changelog

All notable changes to GnarShredder project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Initial project structure with MVVM architecture
- Chat interface with real-time streaming support
- Project browser with file type categorization
- Options panel for gemini-cli configuration
- Left sidebar navigation with emoji icons
- Black glass aesthetic with white text theme
- GeminiCliService for headless CLI integration
- GlassEffectHelper for Windows DWM effects
- ValueConverters for UI data binding
- RelayCommand implementation for MVVM commands
- TabTitleConverter for icon + text navigation

### Changed
- Moved from top navigation bar to left sidebar layout (220px width)
- Updated all components to black background with white text
- Enhanced ComboBox, TextBox, Button, CheckBox with white text
- Added CaretBrush and SelectionBrush to TextBox controls
- Added Border CornerRadius (4px) to all interactive elements
- Set ScrollViewer backgrounds to transparent for consistency

### Fixed
- Fixed filename typo: ValueConverters.cs → ValueConverters.cs
- Added null safety to MainViewModel.SelectTab method
- Added OnPropertyChanged calls for proper UI updates

### Security
- No API keys or secrets in codebase
- All external calls through gemini-cli (headless mode)
- Input validation in all text fields

### Performance
- Streaming JSON parsing for real-time updates
- Lazy loading for project files
- Optimized data binding with INotifyPropertyChanged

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
  - Implementation summary with architecture breakdown
  - Git repository initialization with .gitignore

### Changed
- None (initial release)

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
