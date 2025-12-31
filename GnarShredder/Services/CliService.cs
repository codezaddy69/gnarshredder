using GnarShredder.Models;

namespace GnarShredder.Services;

public class CliService
{
    private readonly ICliProvider _provider;

    public CliService(string cliPath, string model, string outputFormat, bool isOpencode)
    {
        _provider = isOpencode
            ? new OpencodeCliProvider(cliPath, model, outputFormat)
            : new GeminiCliProvider(cliPath, model, outputFormat);
    }

    public Task<ChatMessage> ExecutePromptAsync(
        string prompt,
        string? currentDirectory = null,
        Action<string>? onStreamEvent = null,
        CancellationToken cancellationToken = default)
    {
        return _provider.ExecuteAsync(prompt, currentDirectory, onStreamEvent, cancellationToken);
    }
}
