using System;
using System.Collections.ObjectModel;
using GnarShredder.Models.Core;

namespace GnarShredder.Models
{
    public class ChatSession
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string Title { get; set; } = "Untitled Session";
        public ObservableCollection<ChatMessage> Messages { get; set; } = new();
        public int MessageCount => Messages.Count;
        public int TokenCount { get; set; }
        public double Cost { get; set; }
    }
}