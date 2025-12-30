using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GnarShredder.ViewModels;

namespace GnarShredder.Views;

public partial class ChatView
{
    public ChatView()
    {
        InitializeComponent();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.Property.Name == nameof(DataContext))
        {
            if (e.OldValue is MainViewModel oldVm)
            {
                oldVm.ChatMessages.CollectionChanged -= OnChatMessagesChanged;
            }

            if (e.NewValue is MainViewModel newVm)
            {
                newVm.ChatMessages.CollectionChanged += OnChatMessagesChanged;
            }
        }
    }

    private void OnChatMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            ChatScrollViewer.ScrollToEnd();
        }
    }

    private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel viewModel)
        {
            if (viewModel.SendMessageCommand.CanExecute(null))
            {
                viewModel.SendMessageCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
