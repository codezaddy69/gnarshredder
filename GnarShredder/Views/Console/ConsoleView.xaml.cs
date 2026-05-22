using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GnarShredder.ViewModels;
using GnarShredder.ViewModels.Console;
using GnarShredder.Models.Console;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace GnarShredder.Views.Console;

public partial class ConsoleView : UserControl
{
    public ConsoleView()
    {
        InitializeComponent();
        Loaded += ConsoleView_Loaded;
        DataContextChanged += ConsoleView_DataContextChanged;
    }

    private void ConsoleView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is MainViewModel mainVM && mainVM.ConsoleViewModel != null)
        {
            DataContext = mainVM.ConsoleViewModel;
        }
    }

    private void CommandInputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is ConsoleViewModel vm)
        {
            if (e.Key == Key.Enter)
            {
                if (vm.RunCommandCommand.CanExecute(null))
                {
                    vm.RunCommandCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }
    }

    private void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ConsoleViewModel vm)
        {
            if (vm.RunCommandCommand.CanExecute(null))
            {
                vm.RunCommandCommand.Execute(null);
            }
        }
    }

    private void CopyAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ConsoleViewModel vm)
        {
            var allText = string.Join(Environment.NewLine, vm.ConsoleLog.Select(entry => entry.FormattedEntry));
            System.Windows.Clipboard.SetText(allText);
        }
    }

    private void ConsoleView_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext == null)
        {
            var mainVM = Window.GetWindow(this)?.DataContext as MainViewModel;
            if (mainVM?.ConsoleViewModel != null)
            {
                DataContext = mainVM.ConsoleViewModel;
            }
        }

        if (DataContext is ConsoleViewModel vm)
        {
            vm.ConsoleLog.CollectionChanged += (s, args) =>
            {
                ConsoleScrollViewer.ScrollToBottom();
            };

            // Check if initialization message already exists
            var hasInitMessage = vm.ConsoleLog.Any(entry =>
                entry.Level == LogLevel.Info &&
                entry.Source == LogSource.System &&
                entry.Content.Contains("GnarShredder Console initialized"));

            if (!hasInitMessage)
            {
                vm.ConsoleLog.Add(new ConsoleLogEntry
                {
                    Level = LogLevel.Info,
                    Source = LogSource.System,
                    Content = $"GnarShredder Console initialized\nWorking Directory: {vm.Config.ProjectDirectory}\nType commands and press Enter or click Run to execute."
                });
            }

            // Set focus to input TextBox
            Dispatcher.BeginInvoke(new Action(() => CommandInputTextBox.Focus()),
                System.Windows.Threading.DispatcherPriority.Input);
        }
    }
}
