namespace MicMute.Core.Platform.Audio;

/// <summary>
/// The volumes to go back to for microphones without a mute control, which are muted by turning their
/// volume to 0. Whether such a microphone is muted is always read from its real volume: another app
/// can turn it back up at any time, and MicMute must not call it muted then.
/// </summary>
/// <param name="volumes">Device ID → last volume above 0, kept across restarts (state.json).</param>
/// <param name="changed">Called when <paramref name="volumes"/> has something new to save. Lock it to read it.</param>
public sealed class SoftMuteVolumes(IDictionary<string, int> volumes, Action changed)
{
    /// <summary>Restored when a microphone was already at 0 before MicMute ever saw it higher.</summary>
    private const int DefaultVolume = 100;

    /// <summary>
    /// Devices MicMute itself turned down. A device can report its old volume for a moment after a
    /// change, so this is what tells a quick unmute that there's still something to undo.
    /// </summary>
    private readonly HashSet<string> _muted = new(StringComparer.Ordinal);

    /// <summary>MicMute turned this device down and hasn't turned it up since.</summary>
    public bool IsMuted(string deviceId)
    {
        lock (volumes)
        {
            return _muted.Contains(deviceId);
        }
    }

    /// <summary>Call before turning the device down to 0, with its volume at that point (null if unreadable).</summary>
    public void Mute(string deviceId, int? current)
    {
        lock (volumes)
        {
            _muted.Add(deviceId);
        }

        if (current is > 0)
        {
            Remember(deviceId, current.Value);
        }
    }

    /// <summary>The volume to unmute the device with, or null when it's live already and should be left alone.</summary>
    public int? Unmute(string deviceId, int? current)
    {
        lock (volumes)
        {
            return _muted.Remove(deviceId) || current is not > 0
                ? volumes.TryGetValue(deviceId, out var saved) && saved > 0 ? saved : DefaultVolume
                : null;
        }
    }

    /// <summary>Keeps a new volume for the unmute instead of setting it now, if the device is muted; false if it isn't.</summary>
    public bool TryDefer(string deviceId, int volume, int? current)
    {
        if (!IsMuted(deviceId) || current is > 0)
        {
            return false;
        }

        Remember(deviceId, volume);
        return true;
    }

    private void Remember(string deviceId, int volume)
    {
        lock (volumes)
        {
            if (volumes.TryGetValue(deviceId, out var saved) && saved == volume)
            {
                return;
            }

            volumes[deviceId] = volume;
        }

        changed();
    }
}