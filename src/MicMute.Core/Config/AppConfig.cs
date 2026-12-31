using MicMute.Core.Hotkeys;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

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

    [AllowNull]
    public string DefaultProfile { get; set; } = "Default";

    public List<ProfileConfig> Profiles { get; set; } = [];

    public bool MuteOnStartup { get; set; }

    public bool SwitchProfileOsd { get; set; } = true;

    public bool ForceMicrophoneState { get; set; }

    public bool NotifyForAdminApps { get; set; } = true;

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>Interface language, such as "ar" or "pt-BR". Null follows the system's language.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Language { get; set; }

    public UpdateCheckMode UpdateCheck { get; set; } = UpdateCheckMode.On;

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
        {
            Profiles.Add(ProfileConfig.CreateDefault("Default"));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in Profiles)
        {
            profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Profile" : profile.Name.Trim();
            var baseName = profile.Name;
            var suffix = 2;
            while (!seen.Add(profile.Name))
            {
                profile.Name = $"{baseName} ({suffix++})";
            }

            profile.Normalize();
        }

        if (FindProfile(DefaultProfile) is null)
        {
            DefaultProfile = Profiles[0].Name;
        }

        SchemaVersion = CurrentSchemaVersion;
    }
}