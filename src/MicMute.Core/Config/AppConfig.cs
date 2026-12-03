using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

/// <summary>Root of config.json (schema version 2).</summary>
public sealed class AppConfig
{
    public const int CurrentSchemaVersion = 2;

    [JsonPropertyName("$schema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; } = "https://raw.githubusercontent.com/SaifAqqad/MicMute/main/schema/config.schema.json";

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Version of MicMute 1.x this config was migrated from, if any.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MigratedFrom { get; set; }

    public string DefaultProfile { get; set; } = "Default";

    public List<ProfileConfig> Profiles { get; set; } = [];

    public bool MuteOnStartup { get; set; }

    public bool SwitchProfileOsd { get; set; } = true;

    public bool ForceMicrophoneState { get; set; }

    public bool NotifyForAdminApps { get; set; } = true;

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    public UpdateCheckMode UpdateCheck { get; set; } = UpdateCheckMode.Ask;

    public HotkeySettings Hotkeys { get; set; } = new();

    public IntegrationsConfig Integrations { get; set; } = new();

    /// <summary>Unknown properties are preserved so hand edits are never lost.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public static AppConfig CreateDefault()
    {
        var config = new AppConfig();
        config.Profiles.Add(ProfileConfig.CreateDefault("Default"));
        return config;
    }

    public ProfileConfig? FindProfile(string? name) =>
        name is null ? null : Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.Ordinal));

    public ProfileConfig GetDefaultProfile() => FindProfile(DefaultProfile) ?? Profiles[0];

    /// <summary>Fixes invariants after loading (at least one profile, valid default profile, unique names).</summary>
    public void Normalize()
    {
        if (Profiles.Count == 0)
            Profiles.Add(ProfileConfig.CreateDefault("Default"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in Profiles)
        {
            profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Profile" : profile.Name.Trim();
            var baseName = profile.Name;
            var suffix = 2;
            while (!seen.Add(profile.Name))
                profile.Name = $"{baseName} ({suffix++})";
            profile.Normalize();
        }

        if (FindProfile(DefaultProfile) is null)
            DefaultProfile = Profiles[0].Name;

        SchemaVersion = CurrentSchemaVersion;
    }
}

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public enum UpdateCheckMode
{
    /// <summary>Ask once on first start (v1: AllowUpdateChecker = -1).</summary>
    Ask,
    Off,
    On,
}

public enum LinuxHotkeyBackend
{
    /// <summary>Pick automatically (X11 on X11; Direct input if readable, else Desktop shortcuts on Wayland).</summary>
    Auto,

    /// <summary>Read keyboards and mice directly from /dev/input (needs one-time access).</summary>
    Evdev,

    /// <summary>XDG GlobalShortcuts portal (the desktop binds and confirms the keys).</summary>
    Portal,

    /// <summary>X11 XInput2 / XGrabKey (X11 sessions only).</summary>
    X11,

    /// <summary>Don't listen for keys; only CLI/DBus commands.</summary>
    None,
}

public sealed class HotkeySettings
{
    public LinuxHotkeyBackend LinuxBackend { get; set; } = LinuxHotkeyBackend.Auto;

    /// <summary>Overlay show/hide hotkey (v1: Ctrl+Alt+F9).</summary>
    public HotkeyDefinition? OverlayToggle { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F9] };

    /// <summary>Overlay lock/unlock hotkey (v1: Ctrl+Alt+F10).</summary>
    public HotkeyDefinition? OverlayLock { get; set; } = new() { Keys = [Key.Control, Key.Alt, Key.F10] };
}

public sealed class IntegrationsConfig
{
    public VoicemeeterConfig Voicemeeter { get; set; } = new();

    public OpenRgbConfig OpenRgb { get; set; } = new();
}

public sealed class VoicemeeterConfig
{
    public bool Enabled { get; set; }

    /// <summary>Folder containing VoicemeeterRemote64.dll; null = detect from the registry.</summary>
    public string? Path { get; set; }

    /// <summary>Include Voicemeeter strips/buses in "All Microphones" (v1 issue #105).</summary>
    public bool IncludeInAllMicrophones { get; set; }
}

public sealed class OpenRgbConfig
{
    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 6742;
}
