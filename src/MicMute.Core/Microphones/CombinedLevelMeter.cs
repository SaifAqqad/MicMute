using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Microphones;

/// <summary>Reports the loudest of several level meters ("All Microphones").</summary>
internal sealed class CombinedLevelMeter : ILevelMeter
{
    private readonly List<ILevelMeter> _meters;
    private readonly int[] _levels;

    public CombinedLevelMeter(List<ILevelMeter> meters)
    {
        _meters = meters;
        _levels = new int[meters.Count];
        for (var i = 0; i < meters.Count; i++)
        {
            var index = i;
            meters[i].LevelChanged += level =>
            {
                _levels[index] = level;
                LevelChanged?.Invoke(_levels.Max());
            };
        }
    }

    public event Action<int>? LevelChanged;

    public void Dispose()
    {
        foreach (var meter in _meters)
        {
            meter.Dispose();
        }
    }
}