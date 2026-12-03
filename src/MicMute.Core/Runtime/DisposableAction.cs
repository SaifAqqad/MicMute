namespace MicMute.Core.Runtime;

/// <summary>Runs an action when disposed.</summary>
public sealed class DisposableAction(Action action) : IDisposable
{
    public void Dispose() => action();
}
