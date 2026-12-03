namespace MicMute.Core.Platform;

/// <summary>Peak level of a capture device (0-100), raised periodically while subscribed.</summary>
public interface ILevelMeter : IDisposable
{
    /// <summary>Raised on a background thread with the peak level (0-100).</summary>
    event Action<int>? LevelChanged;
}
