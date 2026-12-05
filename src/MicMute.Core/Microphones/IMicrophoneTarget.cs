using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Microphones;

/// <summary>Something that can be muted: one device, the default device, all devices, a Voicemeeter strip.</summary>
public interface IMicrophoneTarget : IDisposable
{
    /// <summary>Short name for the OSD ("Headset Microphone", "Microphones").</summary>
    string ShortName { get; }

    /// <summary>Full name for actions ("Headset Microphone (Razer Barracuda X)" or a comma-separated list).</summary>
    string FullName { get; }

    bool IsMulti { get; }

    /// <summary>Current mute state, or null when the device is unavailable.</summary>
    bool? GetMuted();

    /// <summary>
    /// Whether a device is muted (or live, for <paramref name="muted"/> false) right now, read from the
    /// device rather than from a change event, which can arrive after MicMute changed it again.
    /// </summary>
    bool AnyDeviceIs(bool muted) => GetMuted() == muted;

    /// <returns>False when the device is unavailable (every device failed, for multi-targets).</returns>
    bool SetMuted(bool muted);

    int? GetVolume();

    void SetVolume(int volume);

    /// <summary>Re-resolves the device after it became unavailable (v1: disable + enable controller).</summary>
    void Reset();

    /// <summary>Mute or volume changed externally (any thread): muted, volume.</summary>
    event Action<bool, int?>? Changed;

    /// <summary>Devices were added/removed (any thread).</summary>
    event Action? DevicesChanged;

    ILevelMeter? CreateLevelMeter();
}