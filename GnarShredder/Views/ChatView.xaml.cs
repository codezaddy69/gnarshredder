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
                UnsubscribeFromMessages(oldVm);
            }

            if (e.NewValue is MainViewModel newVm)
            {
                newVm.ChatMessages.CollectionChanged += OnChatMessagesChanged;
                SubscribeToMessages(newVm);
            }
        }
    }

    private void SubscribeToMessages(MainViewModel viewModel)
    {
        foreach (var message in viewModel.ChatMessages)
        {
            message.PropertyChanged += OnMessagePropertyChanged;
        }
    }

    private void UnsubscribeFromMessages(MainViewModel viewModel)
    {
        foreach (var message in viewModel.ChatMessages)
        {
            message.PropertyChanged -= OnMessagePropertyChanged;
        }
    }

    private void OnChatMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
        {
            // Subscribe to new messages
            foreach (var item in e.NewItems)
            {
                if (item is Models.ChatMessage message)
                {
                    message.PropertyChanged += OnMessagePropertyChanged;
                }
            }

            ChatScrollViewer.ScrollToEnd();
        }
    }

    private void OnMessagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // Scroll smoothly as content updates during streaming
        if (e.PropertyName == nameof(Models.ChatMessage.Content))
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ChatScrollViewer.ScrollToEnd();
            }), System.Windows.Threading.DispatcherPriority.Background);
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
