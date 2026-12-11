using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeLevelMeter : ILevelMeter
{
    public event Action<int>? LevelChanged;

    public bool Disposed { get; private set; }

    public void Report(int level) => LevelChanged?.Invoke(level);

    public void Dispose() => Disposed = true;
}