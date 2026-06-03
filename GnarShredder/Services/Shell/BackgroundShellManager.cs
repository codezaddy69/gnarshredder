using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GnarShredder.Models.Console;

namespace GnarShredder.Services.Shell;

public record ShellCommandResult(string Output, int ExitCode);

public class BackgroundShellManager
{
    private const int MaxQueueSize = 100;
    private readonly Queue<(string Command, LogSource Source, TaskCompletionSource<ShellCommandResult> CompletionSource)> _commandQueue = new();
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly Action<ConsoleLogEntry> _logCallback;
    private string _workingDirectory;
    private int _processing;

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

    public async Task<ShellCommandResult> ExecuteCommandAsync(string command, LogSource source)
    {
        ArgumentException.ThrowIfNullOrEmpty(command);
    if (command.Length > 1024)
        throw new ArgumentException("Command exceeds maximum length of 1024 characters");
        var tcs = new TaskCompletionSource<ShellCommandResult>();

        await _semaphore.WaitAsync();
        try
        {
            if (_commandQueue.Count >= MaxQueueSize)
            {
                _logCallback(new ConsoleLogEntry
                {
                    Level = LogLevel.Warning,
                    Source = source,
                    Content = $"Shell command queue full ({MaxQueueSize}), rejecting command"
                });
                return new ShellCommandResult("Queue full", -1);
            }
            _commandQueue.Enqueue((command, source, tcs));
        }
        finally
        {
            _semaphore.Release();
        }

        if (Interlocked.CompareExchange(ref _processing, 1, 0) == 0)
        {
            _ = ProcessQueueAsync();
        }

        return await tcs.Task;
    }

    private async Task ProcessQueueAsync()
    {
        while (true)
        {
            await _semaphore.WaitAsync();
            try
            {
                if (_commandQueue.Count == 0)
                {
                    Interlocked.Exchange(ref _processing, 0);
                    return;
                }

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
        }
    }

    private async Task<ShellCommandResult> ExecuteShellCommandInternalAsync(string command, LogSource source)
    {
        var workingDir = _workingDirectory;
        if (string.IsNullOrWhiteSpace(workingDir) || !System.IO.Directory.Exists(workingDir))
        {
            workingDir = AppDomain.CurrentDomain.BaseDirectory;
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/bash",
                Arguments = OperatingSystem.IsWindows() ? $"/c {command}" : $"-c \"{command}\"",
                WorkingDirectory = workingDir,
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

        return new ShellCommandResult(string.IsNullOrEmpty(output) ? error : output, process.ExitCode);
    }

}
