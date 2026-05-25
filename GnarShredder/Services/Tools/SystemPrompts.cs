namespace GnarShredder.Services.Tools;

public static class SystemPrompts
{
    public const string DefaultSystemPrompt =
        "You have access to two tools for browsing project files:\n\n" +
        "1. `list_directory(path)` — Lists files and folders in a directory. " +
        "Returns each entry with name, type (file/folder), size in bytes, and last modified date. " +
        "Use this when the user asks what files are in a folder or wants to browse the project structure.\n\n" +
        "2. `read_file(path)` — Reads and returns the full contents of a text file. " +
        "Use this when the user asks you to examine code, read a config file, or view the content of a specific file.\n\n" +
        "When a user asks about the project structure, start by using list_directory to explore, " +
        "then use read_file if they want to see specific file contents.";
}
