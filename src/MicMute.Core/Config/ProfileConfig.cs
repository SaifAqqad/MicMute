using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class ProfileConfig
{
    public string Name { get; set; } = "Default";

    public List<MicrophoneConfig> Microphones { get; set; } = [];

    public List<ActionConfig> Actions { get; set; } = [];

    /// <summary>Lock the microphone volume to this percentage (1-100); null = off.</summary>
    public int? VolumeLock { get; set; }

    public SoundFeedbackConfig Sound { get; set; } = new();

    public OsdConfig Osd { get; set; } = new();

    public OverlayConfig Overlay { get; set; } = new();

    /// <summary>Mute after this many milliseconds without physical input; 0 = off.</summary>
    public long AfkTimeoutMs { get; set; }

    /// <summary>Delay between releasing a push-to-talk key and the audio cutting off.</summary>
    public int PttDelayMs { get; set; } = 100;

    /// <summary>Switch to this profile while one of these apps is running/visible.</summary>
    public List<AppMatcher> LinkedApps { get; set; } = [];

    /// <summary>Only visible (not minimized/hidden) windows activate the linked profile.</summary>
    public bool LinkedAppsForegroundOnly { get; set; } = true;

    /// <summary>Exit MicMute when one of these apps comes to the foreground (anti-cheat workaround).</summary>
    public List<AppMatcher> AutoExitApps { get; set; } = [];

    /// <summary>Stop listening for hotkeys while one of these apps is in the foreground.</summary>
    public List<AppMatcher> PauseHotkeysApps { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public static ProfileConfig CreateDefault(string name) => new()
    {
        Name = name,
        Microphones = [new MicrophoneConfig()],
    };

    public void Normalize()
    {
        if (Microphones.Count == 0)
            Microphones.Add(new MicrophoneConfig());
        if (VolumeLock is <= 0)
            VolumeLock = null;
        if (VolumeLock > 100)
            VolumeLock = 100;
        PttDelayMs = Math.Clamp(PttDelayMs, 0, 5000);
        AfkTimeoutMs = Math.Max(0, AfkTimeoutMs);
        Overlay.Size = Math.Clamp(Overlay.Size, 16, 512);
        Overlay.ActivityIndicator.Threshold = Math.Clamp(Overlay.ActivityIndicator.Threshold, 0, 100);
        Sound.Volume = Math.Clamp(Sound.Volume, 0, 100);
    }
}

public enum HotkeyMode
{
    /// <summary>Separate mute and unmute hotkeys (v1 type 0).</summary>
    Separate,

    /// <summary>One hotkey toggles (v1 type 1).</summary>
    Toggle,

    /// <summary>Unmuted while held (v1 type 2).</summary>
    PushToTalk,

    /// <summary>Muted while held (v1 type 3, "Inverted").</summary>
    PushToMute,
}

public sealed class MicrophoneConfig
{
    public DeviceSelector Device { get; set; } = new();

    public HotkeyMode Mode { get; set; } = HotkeyMode.Toggle;

    /// <summary>For push-to-talk/mute: a short press (&lt; 200 ms) toggles instead.</summary>
    public bool Hybrid { get; set; }

    /// <summary>Mute hotkey; also the toggle/push-to-talk hotkey for single-hotkey modes.</summary>
    public HotkeyDefinition? MuteHotkey { get; set; }

    /// <summary>Unmute hotkey (Separate mode only).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotkeyDefinition? UnmuteHotkey { get; set; }

    [JsonIgnore]
    public bool IsPushMode => Mode is HotkeyMode.PushToTalk or HotkeyMode.PushToMute;

    [JsonIgnore]
    public bool HasHotkeys => MuteHotkey is { IsEmpty: false } || UnmuteHotkey is { IsEmpty: false };
}

public enum DeviceKind
{
    /// <summary>The system default capture device (re-resolved on every use).</summary>
    Default,

    /// <summary>Every capture device.</summary>
    All,

    /// <summary>A specific device by name/ID.</summary>
    Named,

    /// <summary>A Voicemeeter strip or bus (Windows).</summary>
    Voicemeeter,
}

public sealed class DeviceSelector : IEquatable<DeviceSelector>
{
    public DeviceKind Kind { get; set; } = DeviceKind.Default;

    /// <summary>Device name (friendly name / description), or "Strip[0]" / "Bus[1]" for Voicemeeter.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>Platform device ID (endpoint ID / UID / PulseAudio source name), when known.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    /// <summary>Voicemeeter strip property used as the mute switch (Mute, A1..A5, B1..B3).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Property { get; set; }

    public static DeviceSelector Default => new() { Kind = DeviceKind.Default };

    public static DeviceSelector All => new() { Kind = DeviceKind.All };

    public static DeviceSelector Named(string name, string? id = null) => new() { Kind = DeviceKind.Named, Name = name, Id = id };

    public string DisplayName => Kind switch
    {
        DeviceKind.Default => "Default",
        DeviceKind.All => "All Microphones",
        DeviceKind.Voicemeeter => $"Voicemeeter {Name}",
        _ => Name ?? Id ?? "Unknown",
    };

    public bool Equals(DeviceSelector? other) =>
        other is not null && Kind == other.Kind
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(Id, other.Id, StringComparison.Ordinal)
        && string.Equals(Property, other.Property, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as DeviceSelector);

    public override int GetHashCode() => HashCode.Combine(Kind, Name, Id, Property?.ToUpperInvariant());
}

public sealed class SoundFeedbackConfig
{
    public bool Enabled { get; set; }

    /// <summary>Output device name (substring match); null = system default.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Device { get; set; }

    public bool UseCustomSounds { get; set; }

    public int Volume { get; set; } = 100;
}

public sealed class OsdConfig
{
    public bool Enabled { get; set; }

    public bool ExcludeFullscreen { get; set; }

    /// <summary>Use the desktop's own OSD where one exists (KDE Plasma, GNOME with the extension).</summary>
    public bool UseSystemOsd { get; set; } = true;

    /// <summary>Custom position; null = bottom center of the primary display.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScreenPosition? Position { get; set; }
}

public enum OverlayShowWhen
{
    Unmuted,
    Muted,
    Always,
}

public enum OverlayTheme
{
    Dark,
    Light,
}

public sealed class OverlayConfig
{
    public bool Enabled { get; set; }

    public OverlayShowWhen ShowWhen { get; set; } = OverlayShowWhen.Always;

    public OverlayTheme Theme { get; set; } = OverlayTheme.Dark;

    /// <summary>Icon size in pixels (the window adds 5 px padding on each side).</summary>
    public int Size { get; set; } = 48;

    public bool UseCustomIcons { get; set; }

    public ActivityIndicatorConfig ActivityIndicator { get; set; } = new();

    /// <summary>Positions per display, most recently used first.</summary>
    public List<ScreenPosition> Positions { get; set; } = [];
}

public sealed class ActivityIndicatorConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Level (0-100) at which the microphone counts as active.</summary>
    public int Threshold { get; set; } = 20;
}

/// <summary>A position relative to a display (X/Y in the range 0..1 of the display's bounds).</summary>
public sealed class ScreenPosition
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DisplayId { get; set; }

    public double X { get; set; }

    public double Y { get; set; }
}

/// <summary>Matches a running app by executable name, bundle ID, Wayland app_id or desktop-file ID.</summary>
public sealed class AppMatcher
{
    public string Match { get; set; } = string.Empty;

    public AppMatcher()
    {
    }

    public AppMatcher(string match) => Match = match;

    /// <summary>
    /// Case-insensitive match. A trailing ".exe" is ignored on both sides so configs migrated
    /// from Windows ("firefox.exe") also match on macOS/Linux ("firefox").
    /// </summary>
    public bool IsMatch(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(Match))
            return false;
        return string.Equals(Strip(candidate), Strip(Match), StringComparison.OrdinalIgnoreCase);

        static string Strip(string value)
        {
            value = value.Trim();
            return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
        }
    }

    public override string ToString() => Match;
}
