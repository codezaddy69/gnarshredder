using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GnarShredder.ViewModels;
using GnarShredder.ViewModels.Chat;
using GnarShredder.Models.Core;
using UserControl = System.Windows.Controls.UserControl;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace GnarShredder.Views.Chat;

public partial class ChatView : UserControl
{
    public ChatView()
    {
        InitializeComponent();
        DataContextChanged += ChatView_DataContextChanged;
    }

    private void ChatView_DataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs e)
    {
        System.Console.WriteLine($"[DEBUG] ChatView DataContext changed from {e.OldValue?.GetType().Name} to {e.NewValue?.GetType().Name}");
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.Property.Name == nameof(DataContext))
        {
            if (e.OldValue is ChatViewModel oldVm)
            {
                oldVm.ChatMessages.CollectionChanged -= OnChatMessagesChanged;
                UnsubscribeFromMessages(oldVm);
            }

            if (e.NewValue is ChatViewModel newVm)
            {
                newVm.ChatMessages.CollectionChanged += OnChatMessagesChanged;
                SubscribeToMessages(newVm);
            }
        }
    }

    private void SubscribeToMessages(ChatViewModel viewModel)
    {
        foreach (var message in viewModel.ChatMessages)
        {
            message.PropertyChanged += OnMessagePropertyChanged;
        }
    }

    private void UnsubscribeFromMessages(ChatViewModel viewModel)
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
                if (item is ChatMessage message)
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
        if (e.PropertyName == nameof(ChatMessage.Content))
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ChatScrollViewer.ScrollToEnd();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ChatViewModel viewModel)
        {
            if (viewModel.SendMessageCommand.CanExecute(null))
            {
                viewModel.SendMessageCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
