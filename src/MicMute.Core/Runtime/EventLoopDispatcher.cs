using MicMute.Core.Diagnostics;
using System.Diagnostics;
using System.Threading.Channels;

namespace MicMute.Core.Runtime;

/// <summary>A dedicated event-loop thread backed by a channel.</summary>
public sealed class EventLoopDispatcher : IDispatcher, IDisposable
{
    private readonly Channel<Action> _queue = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Thread _thread;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public EventLoopDispatcher(string name = "MicMute.Core")
    {
        _thread = new Thread(Run) { IsBackground = true, Name = name };
        _thread.Start();
    }

    public long NowMs => _clock.ElapsedMilliseconds;

    public bool CheckAccess() => Thread.CurrentThread == _thread;

    public void Post(Action action) => _queue.Writer.TryWrite(action);

    /// <summary>Runs the action on the loop and waits for it (don't call from the loop thread).</summary>
    public T Invoke<T>(Func<T> func)
    {
        if (CheckAccess())
        {
            return func();
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task.GetAwaiter().GetResult();
    }

    public IDisposable Schedule(TimeSpan delay, Action action)
    {
        var handle = new ScheduledWork();
        handle.Timer = new Timer(_ =>
        {
            if (!handle.Cancelled)
            {
                Post(() =>
                {
                    if (!handle.Cancelled)
                    {
                        action();
                    }
                });
            }
        }, null, delay, Timeout.InfiniteTimeSpan);
        return handle;
    }

    public IDisposable Every(TimeSpan interval, Action action)
    {
        var handle = new ScheduledWork();
        handle.Timer = new Timer(_ =>
        {
            if (!handle.Cancelled)
            {
                Post(() =>
                {
                    if (!handle.Cancelled)
                    {
                        action();
                    }
                });
            }
        }, null, interval, interval);
        return handle;
    }

    private void Run()
    {
        var reader = _queue.Reader;
        while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
        {
            while (reader.TryRead(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Error("Dispatcher", "Unhandled exception in core event loop", ex);
                }
            }
        }
    }

    public void Dispose() => _queue.Writer.TryComplete();
}