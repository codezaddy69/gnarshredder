using System;

namespace GnarShredder.Models
{
    public class ShellCommand
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string Command { get; set; } = string.Empty;
        public string Parameters { get; set; } = string.Empty;
        public string Output { get; set; } = string.Empty;
        public int ExitCode { get; set; }
        public bool Success => ExitCode == 0;
    }
}