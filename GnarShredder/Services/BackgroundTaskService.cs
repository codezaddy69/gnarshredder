using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace GnarShredder.Services
{
    public class BackgroundTaskService
    {
        private const int MaxQueueSize = 100;
        private readonly ConcurrentQueue<Task> _taskQueue = new();
        private readonly CancellationTokenSource _cts = new();
        private bool _isRunning;

        public void Start()
        {
            if (_isRunning) return;
            _isRunning = true;
            Task.Run(() => ProcessQueueAsync(_cts.Token));
        }

        public void Stop()
        {
            _cts.Cancel();
            _isRunning = false;
        }

        public void EnqueueTask(Func<Task> taskFactory)
        {
            if (_taskQueue.Count >= MaxQueueSize) return;
            _taskQueue.Enqueue(Task.Run(taskFactory));
        }

        public void EnqueueTask(Action action)
        {
            if (_taskQueue.Count >= MaxQueueSize) return;
            _taskQueue.Enqueue(Task.Run(action));
        }

        private async Task ProcessQueueAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (_taskQueue.TryDequeue(out var task))
                {
                    try
                    {
                        await task;
                    }
                    catch (Exception ex)
                    {
                        // Log error, but continue
                        System.Console.WriteLine($"Background task error: {ex.Message}");
                    }
                }
                else
                {
                    try
                    {
                        await Task.Delay(100, token);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }
    }
}