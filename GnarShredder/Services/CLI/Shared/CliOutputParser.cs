using System.Text.Json;

namespace GnarShredder.Services.CLI.Shared
{
    public static class CliOutputParser
    {
        // Parses a JSON stream fragment and returns the canonical JSON or raw string on failure
        public static string ParseStreamJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return string.Empty;
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.GetRawText();
            }
            catch
            {
                return json;
            }
        }

        // Parses a single event line into (eventName, payload)
        public static (string? eventName, string? payload) ParseEvent(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return (null, null);
            // Simple parsing: assume 'EventName|Payload' or just 'EventName'
            var parts = line.Split('|', 2);
            string? eventName = parts.Length > 0 ? parts[0] : null;
            string? payload = parts.Length > 1 ? parts[1] : null;
            return (eventName, payload);
        }

        // Extracts a metadata object/string from a JSON payload if present
        public static string ExtractMetadata(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return string.Empty;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("metadata", out var meta))
                    return meta.GetRawText();
            }
            catch
            {
                // ignore parsing errors and return empty
            }
            return string.Empty;
        }
    }
}
