using MicMute.Core.Diagnostics;
using System.Diagnostics;
using System.Threading.Channels;

namespace MicMute.Core.Runtime;

/// <summary>Deterministic dispatcher for tests: runs posts inline and advances virtual time on demand.</summary>
public sealed class ManualDispatcher : IDispatcher
{
    private readonly List<(long Due, long Interval, Action Action, ScheduledWork Handle)> _timers = [];

    public long NowMs { get; private set; }

    public bool CheckAccess() => true;

    public void Post(Action action) => action();

    public IDisposable Schedule(TimeSpan delay, Action action)
    {
        var handle = new ScheduledWork();
        _timers.Add((NowMs + (long)delay.TotalMilliseconds, 0, action, handle));
        return handle;
    }

    public IDisposable Every(TimeSpan interval, Action action)
    {
        var handle = new ScheduledWork();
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
            {
                break;
            }

            _timers.Remove(next);
            NowMs = next.Due;
            if (next.Interval > 0)
            {
                _timers.Add((next.Due + next.Interval, next.Interval, next.Action, next.Handle));
            }

            next.Action();
        }
        _timers.RemoveAll(t => t.Handle.Cancelled);
        NowMs = target;
    }
}