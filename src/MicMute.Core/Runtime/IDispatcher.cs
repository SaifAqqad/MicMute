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
