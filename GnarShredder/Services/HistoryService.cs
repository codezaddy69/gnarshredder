using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using GnarShredder.Models;

namespace GnarShredder.Services
{
    public class HistoryService
    {
        private readonly string _historyDir;
        private readonly string _sessionsDir;
        private readonly string _commandsFile;

        public HistoryService()
        {
            _historyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GnarShredder", "history");
            _sessionsDir = Path.Combine(_historyDir, "sessions");
            _commandsFile = Path.Combine(_historyDir, "shell_commands.json");

            Directory.CreateDirectory(_sessionsDir);
        }

        public void SaveChatSession(ChatSession session)
        {
            var fileName = $"{session.Id}.json";
            var filePath = Path.Combine(_sessionsDir, fileName);

            var json = JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }

        public ObservableCollection<ChatSession> LoadChatSessions()
        {
            var sessions = new ObservableCollection<ChatSession>();

            if (!Directory.Exists(_sessionsDir)) return sessions;

            foreach (var file in Directory.GetFiles(_sessionsDir, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var session = JsonSerializer.Deserialize<ChatSession>(json);
                    if (session != null)
                    {
                        sessions.Add(session);
                    }
                }
                catch { }
            }

            return sessions;
        }

        public void LogShellCommand(ShellCommand command)
        {
            var commands = LoadShellCommands();
            commands.Add(command);

            var json = JsonSerializer.Serialize(commands, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_commandsFile, json);
        }

        public ObservableCollection<ShellCommand> LoadShellCommands()
        {
            if (!File.Exists(_commandsFile)) return new ObservableCollection<ShellCommand>();

            try
            {
                var json = File.ReadAllText(_commandsFile);
                return JsonSerializer.Deserialize<ObservableCollection<ShellCommand>>(json) ?? new ObservableCollection<ShellCommand>();
            }
            catch
            {
                return new ObservableCollection<ShellCommand>();
            }
        }
    }
}