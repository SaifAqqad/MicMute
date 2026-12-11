using CommunityToolkit.Mvvm.ComponentModel;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;

namespace MicMute.App.ViewModels;

/// <summary>
/// A profile's live microphone level, for the level bars beside its sound thresholds. It only listens
/// while a bar holds it (<see cref="Acquire"/>), so an open settings window doesn't keep the
/// microphones metered.
/// </summary>
public sealed partial class MicLevelMonitor(ISettingsHost host, Func<IReadOnlyList<DeviceSelector>> devices) : ObservableObject
{
    /// <summary>How long the level has to stay at zero before the bar says why.</summary>
    private const int SilentMs = 1500;

    private IDisposable? _watch;
    private int _holders;
    private long _lastHeardMs;
    private long _nextStateCheckMs;

    /// <summary>The current level, 0-100.</summary>
    [ObservableProperty]
    public partial int Level { get; private set; }

    /// <summary>
    /// A new reading, even one equal to the last: a bar that keeps something lit for a while after
    /// the level drops needs the time to move on.
    /// </summary>
    public event Action? Sampled;

    /// <summary>Nothing is heard because the microphone is muted: a muted device reports silence.</summary>
    [ObservableProperty]
    public partial bool IsMutedSilence { get; private set; }

    /// <summary>Starts listening, if no one else already is. Dispose the result to stop.</summary>
    public IDisposable Acquire()
    {
        if (_holders++ == 0)
        {
            _lastHeardMs = Environment.TickCount64;
            _watch = host.WatchMicrophoneLevel(devices(), OnLevel);
        }

        var released = false;
        return new Release(() =>
        {
            if (released)
            {
                return;
            }

            released = true;
            if (--_holders == 0)
            {
                _watch?.Dispose();
                _watch = null;
                Level = 0;
                IsMutedSilence = false;
            }
        });
    }

    private void OnLevel(int level)
    {
        if (_holders == 0)
        {
            return;
        }

        Level = level;
        var now = Environment.TickCount64;
        if (level > 0)
        {
            _lastHeardMs = now;
            IsMutedSilence = false;
        }
        else if (now - _lastHeardMs >= SilentMs && now >= _nextStateCheckMs)
        {
            _nextStateCheckMs = now + 500; // asking the app for its state crosses threads
            IsMutedSilence = host.CurrentState == MicState.Muted;
        }

        Sampled?.Invoke();
    }

    private sealed class Release(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}