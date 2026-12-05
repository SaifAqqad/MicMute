namespace MicMute.Core.Platform.Audio;

/// <summary>A capture (input) device.</summary>
/// <param name="Id">Platform ID: Windows endpoint ID, macOS device UID, PulseAudio source name.</param>
/// <param name="Name">Friendly name, e.g. "Headset Microphone (Razer Barracuda X)".</param>
public sealed record AudioDevice(string Id, string Name, bool IsDefault, bool CanMute = true, bool CanSetVolume = true)
{
    /// <summary>The part before " (", as v1 shows on the OSD ("Headset Microphone").</summary>
    public string ShortName
    {
        get
        {
            var index = Name.IndexOf(" (", StringComparison.Ordinal);
            return index > 0 && Name.EndsWith(')') ? Name[..index] : Name;
        }
    }

    /// <summary>The part inside the parentheses ("Razer Barracuda X"), used for cross-OS name matching.</summary>
    public string? ProductName
    {
        get
        {
            var index = Name.IndexOf(" (", StringComparison.Ordinal);
            return index > 0 && Name.EndsWith(')') ? Name[(index + 2)..^1] : null;
        }
    }
}