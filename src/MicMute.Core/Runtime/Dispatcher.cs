using System.Diagnostics;
using System.Threading.Channels;
using MicMute.Core.Diagnostics;

namespace MicMute.Core.Runtime;

/// <summary>Serializes all core state changes onto one thread (replaces AutoHotkey's "Critical").</summary>
public interface IDispatcher
{
    /// <summary>Monotonic time in milliseconds.</summary>
    long NowMs { get; }

    bool CheckAccess();

    void Post(Action action);

    /// <summary>Runs <paramref name="action"/> after <paramref name="delay"/>; dispose the result to cancel.</summary>
    IDisposable Schedule(TimeSpan delay, Action action);

    /// <summary>Runs <paramref name="action"/> every <paramref name="interval"/>; dispose to stop.</summary>
    IDisposable Every(TimeSpan interval, Action action);
}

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
            return func();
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
        var handle = new TimerHandle();
        handle.Timer = new Timer(_ =>
        {
            if (!handle.Cancelled)
                Post(() =>
                {
                    if (!handle.Cancelled)
                        action();
                });
        }, null, delay, Timeout.InfiniteTimeSpan);
        return handle;
    }

    public IDisposable Every(TimeSpan interval, Action action)
    {
        var handle = new TimerHandle();
        handle.Timer = new Timer(_ =>
        {
            if (!handle.Cancelled)
                Post(() =>
                {
                    if (!handle.Cancelled)
                        action();
                });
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

    private sealed class TimerHandle : IDisposable
    {
        public Timer? Timer { get; set; }

        public volatile bool Cancelled;

        public void Dispose()
        {
            Cancelled = true;
            Timer?.Dispose();
        }
    }
}

/// <summary>Deterministic dispatcher for tests: runs posts inline and advances virtual time on demand.</summary>
public sealed class ManualDispatcher : IDispatcher
{
    private readonly List<(long Due, long Interval, Action Action, Handle Handle)> _timers = [];

    public long NowMs { get; private set; }

    public bool CheckAccess() => true;

    public void Post(Action action) => action();

    public IDisposable Schedule(TimeSpan delay, Action action)
    {
        var handle = new Handle();
        _timers.Add((NowMs + (long)delay.TotalMilliseconds, 0, action, handle));
        return handle;
    }

    public IDisposable Every(TimeSpan interval, Action action)
    {
        var handle = new Handle();
        var ms = Math.Max(1, (long)interval.TotalMilliseconds);
        _timers.Add((NowMs + ms, ms, action, handle));
        return handle;
    }

    public void Advance(long ms)
    {
        var target = NowMs + ms;
        while (true)
        {
            var next = _timers.Where(t => !t.Handle.Cancelled && t.Due <= target).OrderBy(t => t.Due).FirstOrDefault();
            if (next.Action is null)
                break;
            _timers.Remove(next);
            NowMs = next.Due;
            if (next.Interval > 0)
                _timers.Add((next.Due + next.Interval, next.Interval, next.Action, next.Handle));
            next.Action();
        }
        _timers.RemoveAll(t => t.Handle.Cancelled);
        NowMs = target;
    }

    private sealed class Handle : IDisposable
    {
        public bool Cancelled { get; private set; }

        public void Dispose() => Cancelled = true;
    }
}
