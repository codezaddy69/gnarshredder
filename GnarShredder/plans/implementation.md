Implementation Plan - Bubble Display Fix
2026-01-03 03:00:00
For your approval.

Todo Checklist:
[ ] Phase 1: Update ChatView.xaml bindings

________________________

A. Directory
Draw up a Viz tree of files to be created w icons

📁 GnarShredder/
└── 📄 Views/Chat/ChatView.xaml (modified - binding paths)

B. Component Tree
Draw up a Viz tree of components to be created by file

📄 ChatView.xaml
├── 🎨 User Bubble Color Binding (RelativeSource Window)
└── 🤖 AI Bubble Color Binding (RelativeSource Window)

________________________

1. Full investigation into each component to change. Breakdown of all changes to be made.
- ChatView.xaml: Update DataTrigger bindings for Role="User" and Role="Assistant" to change RelativeSource from AncestorType=UserControl to AncestorType=Window, allowing access to MainViewModel.Config for bubble colors.

2. Full investigation to track all functions or code snippets are to be moved or refactored. Add to todo list.
- No functions or code snippets to move or refactor.

3. Make sure not to break any current systems.
- Preserves existing UI structure and other bindings; only corrects color binding paths.

Statistics
# of Lines of code to change: 2
# of New functions / components: 0
# of New files: 0
# of (insert funny thing from code you noticed): 1 (the bubbles are like chat bubbles in a soda, popping with color)
# Total cups of coffee: 1

Be sure to ask Clarifying Questions
- None at this time.

Make suggestions for
1. For Speed: Cache color values in ChatViewModel to avoid repeated binding lookups.
2. For Efficiency: Use static resources for default colors to reduce converter calls.
3. For Complexity / Scalability: Implement theme system for multiple color schemes beyond just user/ai.

Display: Plan is viewable in plans/implementation.md