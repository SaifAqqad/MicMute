namespace MicMute.Core.Runtime;

/// <summary>A scheduled or repeating piece of work; disposing it cancels it.</summary>
internal sealed class ScheduledWork : IDisposable
{
    private volatile bool _cancelled;

    public Timer? Timer { get; set; }

    public bool Cancelled => _cancelled;

    public void Dispose()
    {
        _cancelled = true;
        Timer?.Dispose();
    }
}
