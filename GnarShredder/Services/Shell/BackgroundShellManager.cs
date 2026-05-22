using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Console;

namespace GnarShredder.Services.Shell;

public record ShellCommandResult(string Output, int ExitCode);

public class BackgroundShellManager
{
    private readonly Queue<(string Command, LogSource Source, TaskCompletionSource<ShellCommandResult> CompletionSource)> _commandQueue = new();
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly Action<ConsoleLogEntry> _logCallback;
    private string _workingDirectory;
    private readonly HashSet<string> _dangerousCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "rm", "del", "format", "fdisk", "mkfs", "dd"
    };

    public BackgroundShellManager(Action<ConsoleLogEntry> logCallback, string workingDirectory)
    {
        _logCallback = logCallback;
        _workingDirectory = workingDirectory;
    }

    public void SetWorkingDirectory(string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && System.IO.Directory.Exists(path))
        {
            _workingDirectory = path;
        }
    }

    public async Task<ShellCommandResult> ExecuteCommandAsync(string command, LogSource source, bool requireConfirmation = false)
    {
        var tcs = new TaskCompletionSource<ShellCommandResult>();

        await _semaphore.WaitAsync();
        try
        {
            _commandQueue.Enqueue((command, source, tcs));
        }
        finally
        {
            _semaphore.Release();
        }

        _ = ProcessQueueAsync();

        return await tcs.Task;
    }

    private async Task ProcessQueueAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_commandQueue.Count == 0) return;

            var (command, source, completionSource) = _commandQueue.Dequeue();

            try
            {
                var result = await ExecuteShellCommandInternalAsync(command, source);
                completionSource.SetResult(result);
            }
            catch (Exception ex)
            {
                _logCallback(new ConsoleLogEntry
                {
                    Level = LogLevel.Error,
                    Source = source,
                    Content = $"Command failed: {ex.Message}",
                    Traceback = ex.StackTrace
                });
                completionSource.SetException(ex);
            }
        }
        finally
        {
            _semaphore.Release();
        }

        if (_commandQueue.Count > 0)
        {
            _ = ProcessQueueAsync();
        }
    }

    private async Task<ShellCommandResult> ExecuteShellCommandInternalAsync(string command, LogSource source)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/bash",
                Arguments = OperatingSystem.IsWindows() ? $"/c {command}" : $"-c \"{command}\"",
                WorkingDirectory = _workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        process.OutputDataReceived += (sender, args) =>
        {
            if (args.Data != null)
            {
                outputBuilder.AppendLine(args.Data);
            }
        };

        process.ErrorDataReceived += (sender, args) =>
        {
            if (args.Data != null)
            {
                errorBuilder.AppendLine(args.Data);
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        await process.WaitForExitAsync();

        var output = outputBuilder.ToString();
        var error = errorBuilder.ToString();

        if (process.ExitCode != 0 && !string.IsNullOrEmpty(error))
        {
            _logCallback(new ConsoleLogEntry
            {
                Level = LogLevel.Error,
                Source = source,
                Content = $"Exit code: {process.ExitCode}\n{error}"
            });
        }

        return new ShellCommandResult(string.IsNullOrEmpty(output) ? error : output, process.ExitCode);
    }

    public Task<bool> VerifyCommandSyntax(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return Task.FromResult(false);
        }

        var commandParts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (commandParts.Length == 0)
        {
            return Task.FromResult(false);
        }

        var baseCommand = commandParts[0].ToLowerInvariant();

        // Check for dangerous commands
        if (_dangerousCommands.Contains(baseCommand))
        {
            // Check if it's a particularly dangerous variant
            if (command.Contains("-rf", StringComparison.OrdinalIgnoreCase) ||
                command.Contains("/s", StringComparison.OrdinalIgnoreCase) ||
                command.Contains("*", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(false);
            }
        }

        return Task.FromResult(true);
    }
}
