using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GnarShredder.ViewModels;

namespace GnarShredder.Views;

public partial class ConsoleView : UserControl
{
    public ConsoleView()
    {
        InitializeComponent();
    }

    private void CommandInputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm)
        {
            vm.RunCommandCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ConsoleView_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.ConsoleLog.CollectionChanged += (s, args) =>
            {
                ConsoleScrollViewer.ScrollToBottom();
            };
        }
    }
}
