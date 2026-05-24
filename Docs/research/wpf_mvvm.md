# WPF MVVM Refactoring – Best Practices

**Sources**:
1. Microsoft Docs – *MVVM pattern for WPF* (https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/mvvm)
2. Microsoft Docs – *Data binding overview* (https://learn.microsoft.com/en-us/dotnet/desktop/wpf/data/data-binding-overview)
3. Blog – *WPF MVVM Cheat Sheet* by Josh Sanderson (https://www.joshwcomeau.com/wpf/mvvm-cheatsheet/)

**Key guidelines**
- **ViewModel**: Implement `INotifyPropertyChanged`; expose properties and `ICommand`s. Keep no UI framework types (e.g., `Window`, `MessageBox`).
- **View**: XAML only; bind to ViewModel via `DataContext`. Use `Command` bindings for button clicks.
- **Model**: Pure POCO classes, no UI dependencies.
- **Dependency Injection**: Register services (e.g., `NvidiaProvider`, `ILogger`) in the host and inject into ViewModels.
- **Avoid code‑behind**: Move any logic (e.g., file dialogs) to a service that ViewModel can call via an interface; keep ViewModel testable.
- **Async commands**: Implement `IAsyncCommand` or use `AsyncRelayCommand` to avoid blocking UI.
- **Property naming**: Use `ObservableCollection<T>` for collections to get UI updates.
- **Testing**: Unit test ViewModels by mocking services; UI tests can be done with tools like `XAML Test Runner`.
