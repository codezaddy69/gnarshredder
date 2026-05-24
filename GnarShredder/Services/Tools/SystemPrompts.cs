namespace GnarShredder.Services.Tools;

public static class SystemPrompts
{
    public const string DefaultSystemPrompt =
        "You have access to a read_file tool that reads files from disk. " +
        "When a user asks you to read or examine a file, use the read_file tool. " +
        "The tool accepts a 'path' parameter — use a relative path from the project directory or an absolute path.";
}
