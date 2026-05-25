using System;
using System.Collections.ObjectModel;
using System.Windows;
using GnarShredder.Models;
using GnarShredder.Services;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels
{
    public class HistoryViewModel : ViewModelBase
    {
        private readonly HistoryService _historyService;
        private readonly MainViewModel _mainViewModel;

        public ObservableCollection<ChatSession> ChatSessions { get; } = new();
        public ObservableCollection<ShellCommand> ShellCommands { get; } = new();

        public HistoryViewModel(MainViewModel mainViewModel, HistoryService historyService)
        {
            _mainViewModel = mainViewModel;
            _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));

            LoadHistory();
        }

        public void LoadHistory()
        {
            ChatSessions.Clear();
            foreach (var session in _historyService.LoadChatSessions())
            {
                ChatSessions.Add(session);
            }

            ShellCommands.Clear();
            foreach (var command in _historyService.LoadShellCommands())
            {
                ShellCommands.Add(command);
            }
        }

        public RelayCommand<ChatSession> LoadSessionReplaceCommand => new RelayCommand<ChatSession>(LoadSessionReplace);
        public RelayCommand<ChatSession> LoadSessionAppendCommand => new RelayCommand<ChatSession>(LoadSessionAppend);

        private void LoadSessionReplace(ChatSession session)
        {
            if (session?.Messages == null) return;

#pragma warning disable CS8602 // Dereference of a possibly null reference - checked above
            _mainViewModel.ChatViewModel.ChatMessages.Clear();
            foreach (var message in session.Messages)
            {
                _mainViewModel.ChatViewModel.ChatMessages.Add(message);
            }
#pragma warning restore CS8602
        }

        private void LoadSessionAppend(ChatSession session)
        {
            if (session?.Messages == null) return;

#pragma warning disable CS8602 // Dereference of a possibly null reference - checked above
            foreach (var message in session.Messages)
            {
                _mainViewModel.ChatViewModel.ChatMessages.Add(message);
            }
#pragma warning restore CS8602
        }
    }
}