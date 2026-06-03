using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using GnarShredder.Models;
using GnarShredder.Models.Core;

namespace GnarShredder.Services
{
    public class HistoryService
    {
        private readonly AppConfig _config;

        public HistoryService(AppConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        private string HistoryDir => Path.Combine(_config.ProjectDirectory, ".gnar-history");
        private string SessionsDir => Path.Combine(HistoryDir, "sessions");
        private string CommandsFile => Path.Combine(HistoryDir, "shell_commands.json");

        public void SaveChatSession(ChatSession session)
        {
            if (session == null) return;
            if (string.IsNullOrWhiteSpace(_config.ProjectDirectory)) return;
            Directory.CreateDirectory(SessionsDir);
            var fileName = $"{session.Id}.json";
            var filePath = Path.Combine(SessionsDir, fileName);
            var json = JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
        }

        public ObservableCollection<ChatSession> LoadChatSessions()
        {
            var sessions = new ObservableCollection<ChatSession>();
            if (string.IsNullOrWhiteSpace(_config.ProjectDirectory)) return sessions;
            if (!Directory.Exists(SessionsDir)) return sessions;

            foreach (var file in Directory.GetFiles(SessionsDir, "*.json"))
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
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to load chat session from {file}: {ex.Message}");
                }
            }

            return sessions;
        }

        public void LogShellCommand(ShellCommand command)
        {
            if (command == null) return;
            if (string.IsNullOrWhiteSpace(_config.ProjectDirectory)) return;
            Directory.CreateDirectory(HistoryDir);
            var commands = LoadShellCommands();
            commands.Add(command);
            var json = JsonSerializer.Serialize(commands, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(CommandsFile, json);
        }

        public ObservableCollection<ShellCommand> LoadShellCommands()
        {
            if (string.IsNullOrWhiteSpace(_config.ProjectDirectory)) return new ObservableCollection<ShellCommand>();
            if (!File.Exists(CommandsFile)) return new ObservableCollection<ShellCommand>();

            try
            {
                var json = File.ReadAllText(CommandsFile);
                return JsonSerializer.Deserialize<ObservableCollection<ShellCommand>>(json) ?? new ObservableCollection<ShellCommand>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load shell commands: {ex.Message}");
                return new ObservableCollection<ShellCommand>();
            }
        }
    }
}
