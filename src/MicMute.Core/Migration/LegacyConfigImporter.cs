using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MicMute.Core.Migration;

/// <summary>
/// One-time importer for MicMute 1.x configs: 1.2+ JSON (profiles with microphone arrays),
/// 1.1 JSON (one microphone per profile) and the pre-profiles config.ini.
/// </summary>
public sealed partial class LegacyConfigImporter(LegacyImportOptions? options = null) : ILegacyConfigImporter
{
    private const string Source = "Migration";
    private static readonly string[] SoundNames = ["mute", "unmute", "ptt_on", "ptt_off"];
    private static readonly string[] SoundExtensions = [".wav", ".mp3", ".ogg", ".flac"];
    private static readonly string[] IconNames = ["overlay_mute", "overlay_unmute"];
    private static readonly string[] IconExtensions = [".ico", ".png", ".jpg", ".jpeg"];

    private readonly LegacyImportOptions _options = options ?? new LegacyImportOptions();

    public bool IsLegacy(string text, string path)
    {
        if (path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) || text.TrimStart().StartsWith("[settings]", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            if (JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) is not JsonObject root)
            {
                return false;
            }

            return !root.Has("SchemaVersion") && root.Get("Profiles") is JsonArray or JsonObject;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    (AppConfig Config, object Report) ILegacyConfigImporter.Import(string text, string path)
    {
        var (config, report) = Import(text, path);
        return (config, report);
    }

    public (AppConfig Config, MigrationReport Report) Import(string text, string path)
    {
        var report = new MigrationReport { SourcePath = path };
        var root = IsIni(text, path) ? ReadIni(text) : ParseJson(text);
        var config = new AppConfig();

        report.FromVersion = root.GetString("Version") ?? (IsIni(text, path) ? "1.0" : "1.x");
        config.MigratedFrom = report.FromVersion;

        config.MuteOnStartup = root.GetBool("MuteOnStartup") ?? false;
        config.SwitchProfileOsd = root.GetBool("SwitchProfileOSD") ?? true;
        config.ForceMicrophoneState = root.GetBool("ForceMicrophoneState") ?? false;
        config.NotifyForAdminApps = root.GetBool("NotifyForAdminApps") ?? true;
        config.Theme = root.GetInt("PreferTheme") switch
        {
            0 => ThemePreference.Light,
            1 => ThemePreference.Dark,
            _ => ThemePreference.System,
        };
        config.UpdateCheck = root.GetInt("AllowUpdateChecker") switch
        {
            0 => UpdateCheckMode.Off,
            1 => UpdateCheckMode.On,
            _ => UpdateCheckMode.On,
        };
        config.Integrations.Voicemeeter.Enabled = root.GetBool("VoicemeeterIntegration") ?? false;
        var vmPath = root.GetString("VoicemeeterPath");
        config.Integrations.Voicemeeter.Path = string.IsNullOrWhiteSpace(vmPath) ? null : vmPath;
        if (config.Integrations.Voicemeeter.Enabled && !OperatingSystem.IsWindows())
        {
            report.Add(MigrationNoteKind.Unsupported, null, "Voicemeeter integration only works on Windows; Voicemeeter microphones are kept but inactive.");
        }

        var rootCustomSounds = root.GetBool("UseCustomSounds");

        foreach (var node in root.GetList("Profiles"))
        {
            if (node is JsonObject profileObj)
            {
                config.Profiles.Add(ImportProfile(profileObj, rootCustomSounds, report));
            }
        }

        var defaultProfile = root.GetString("DefaultProfile");
        if (!string.IsNullOrWhiteSpace(defaultProfile) && config.Profiles.Any(p => p.Name == defaultProfile))
        {
            config.DefaultProfile = defaultProfile;
        }
        else if (config.Profiles.Count > 0)
        {
            config.DefaultProfile = config.Profiles[0].Name;
            if (!string.IsNullOrWhiteSpace(defaultProfile))
            {
                report.Add(MigrationNoteKind.Adjusted, null, $"Default profile '{defaultProfile}' didn't exist; using '{config.DefaultProfile}'.");
            }
        }

        CopyAssets(path, report);
        foreach (var note in report.Notes)
        {
            Log.Info(Source, note.ToString());
        }

        return (config, report);
    }

    private ProfileConfig ImportProfile(JsonObject obj, bool? rootCustomSounds, MigrationReport report)
    {
        var name = obj.GetString("ProfileName")?.Trim();
        var profile = new ProfileConfig { Name = string.IsNullOrEmpty(name) ? "Default" : name };
        var p = profile.Name;

        // Microphones: 1.2+ stores an array; 1.1 stored one name plus profile-level hotkeys.
        var micNode = obj.Get("Microphone");
        if (micNode is JsonValue)
        {
            profile.Microphones.Add(ImportMicrophone(obj, report, p));
            report.Add(MigrationNoteKind.Info, p, "Converted a MicMute 1.1 single-microphone profile.");
        }
        else
        {
            foreach (var mic in obj.GetList("Microphone"))
            {
                if (mic is JsonObject micObj)
                {
                    profile.Microphones.Add(ImportMicrophone(micObj, report, p));
                }
            }
        }

        foreach (var action in obj.GetList("MicrophoneActions"))
        {
            if (action is JsonObject actionObj && ImportAction(actionObj, profile, report, p) is { } converted)
            {
                profile.Actions.Add(converted);
            }
        }

        var volumeLock = obj.GetInt("MicrophoneVolumeLock") ?? 0;
        profile.VolumeLock = volumeLock > 0 ? Math.Min(volumeLock, 100) : null;

        profile.Sound.Enabled = obj.GetBool("SoundFeedback") ?? false;
        var device = obj.GetString("SoundFeedbackDevice");
        profile.Sound.Device = string.IsNullOrWhiteSpace(device) || device.Equals("Default", StringComparison.OrdinalIgnoreCase) ? null : device;
        profile.Sound.UseCustomSounds = obj.GetBool("SoundFeedbackUseCustomSounds") ?? rootCustomSounds ?? false;

        profile.Osd.Enabled = obj.GetBool("OnscreenFeedback") ?? false;
        profile.Osd.ExcludeFullscreen = obj.GetBool("ExcludeFullscreen") ?? false;
        if (obj.GetObject("OSDPos") is { } osdPos)
        {
            var x = osdPos.GetInt("x") ?? -1;
            var y = osdPos.GetInt("y") ?? -1;
            if (x != -1 && y != -1)
            {
                profile.Osd.Position = _options.AbsolutePositionConverter?.Invoke(x, y);
                // A custom position is only meaningful with MicMute's own OSD.
                profile.Osd.UseSystemOsd = false;
                report.Add(
                    profile.Osd.Position is null ? MigrationNoteKind.Adjusted : MigrationNoteKind.Info,
                    p,
                    profile.Osd.Position is null
                        ? $"OSD position ({x}, {y}) couldn't be matched to a display; it was reset to the default position."
                        : $"OSD position ({x}, {y}) converted to a display-relative position.");
            }
        }

        var afk = obj.GetLong("afkTimeout") ?? 0;
        if (afk is > 0 and < 1000)
        {
            profile.AfkTimeoutMs = afk * 60_000;
            report.Add(MigrationNoteKind.Adjusted, p, $"AFK timeout of {afk} (minutes, pre-1.2 format) converted to {afk} min.");
        }
        else
        {
            profile.AfkTimeoutMs = Math.Max(0, afk);
        }

        // 1.x had one delay per profile; 2.0 keeps one per microphone.
        var releaseDelay = obj.GetInt("PTTDelay") ?? 100;
        foreach (var microphone in profile.Microphones)
        {
            microphone.ReleaseDelayMs = releaseDelay;
        }

        var linkedApp = obj.GetString("LinkedApp");
        if (!string.IsNullOrWhiteSpace(linkedApp))
        {
            profile.LinkedApps.Add(new AppMatcher(linkedApp.Trim()));
        }

        profile.LinkedAppsForegroundOnly = obj.GetBool("ForegroundAppsOnly") ?? true;

        foreach (var app in obj.GetList("AutoExitApps"))
        {
            if (TolerantJson.AsString(app) is { Length: > 0 } appName)
            {
                profile.AutoExitApps.Add(new AppMatcher(appName.Trim()));
            }
        }

        ImportOverlay(obj.GetObject("OnscreenOverlay"), profile.Overlay, report, p);

        if (obj.Has("UpdateWithSystem"))
        {
            report.Add(MigrationNoteKind.Unsupported, p, "The old 'UpdateWithSystem' option was removed (the state always follows the system now).");
        }

        return profile;
    }

    private MicrophoneConfig ImportMicrophone(JsonObject obj, MigrationReport report, string profile)
    {
        var mic = new MicrophoneConfig { Device = ImportDevice(obj.GetString("Name") ?? obj.GetString("Microphone"), obj.GetString("VMRStripProperty")) };

        var muteText = obj.GetString("MuteHotkey") ?? string.Empty;
        var unmuteText = obj.GetString("UnmuteHotkey") ?? string.Empty;
        var pushToTalk = obj.GetBool("PushToTalk") ?? false;
        var inverted = obj.GetBool("Inverted") ?? false;

        // Same rule as v1's UI_setProfile.
        mic.Mode = !string.Equals(muteText, unmuteText, StringComparison.Ordinal) ? HotkeyMode.Separate
            : inverted ? HotkeyMode.PushToMute
            : pushToTalk ? HotkeyMode.PushToTalk
            : HotkeyMode.Toggle;
        if (mic.IsPushMode && (obj.GetBool("HybridPTT") ?? false))
        {
            mic.HoldAction = mic.Mode == HotkeyMode.PushToMute ? HoldAction.Mute : HoldAction.Unmute;
            mic.Mode = HotkeyMode.Auto;
        }

        mic.MuteHotkey = ImportHotkey(muteText, report, profile, mic.Device.DisplayName);
        if (mic.Mode == HotkeyMode.Separate)
        {
            mic.UnmuteHotkey = ImportHotkey(unmuteText, report, profile, mic.Device.DisplayName);
        }

        if (mic.Device.Kind == DeviceKind.Named && !string.IsNullOrEmpty(mic.Device.Name))
        {
            report.Add(MigrationNoteKind.Info, profile, $"Microphone '{mic.Device.Name}' will be matched by name.");
        }

        return mic;
    }

    private static DeviceSelector ImportDevice(string? name, string? vmProperty)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Equals("Default", StringComparison.OrdinalIgnoreCase) || name.Equals("capture", StringComparison.OrdinalIgnoreCase))
        {
            return DeviceSelector.Default;
        }

        if (name.Equals("All Microphones", StringComparison.OrdinalIgnoreCase))
        {
            return DeviceSelector.All;
        }

        var vm = VoicemeeterRegex().Match(name);
        if (vm.Success)
        {
            var type = vm.Groups["type"].Value.Equals("bus", StringComparison.OrdinalIgnoreCase) ? "Bus" : "Strip";
            return new DeviceSelector
            {
                Kind = DeviceKind.Voicemeeter,
                Name = $"{type}[{vm.Groups["index"].Value}]",
                Property = type == "Strip" && !string.IsNullOrWhiteSpace(vmProperty) ? vmProperty.Trim().ToUpperInvariant() : null,
            };
        }

        return DeviceSelector.Named(name);
    }

    private HotkeyDefinition? ImportHotkey(string text, MigrationReport report, string profile, string mic)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (AhkHotkeyParser.TryParse(text, out var hotkey, out var error, _options.VirtualKeyMapper))
        {
            return hotkey;
        }

        report.Add(MigrationNoteKind.Warning, profile, $"Hotkey '{text}' for {mic} couldn't be converted ({error}); please record it again.");
        return new HotkeyDefinition { Legacy = text };
    }

    private ActionConfig? ImportAction(JsonObject obj, ProfileConfig profile, MigrationReport report, string p)
    {
        var type = obj.GetString("Type") ?? string.Empty;
        switch (type.ToUpperInvariant())
        {
            case "PROGRAM":
                return new ProgramActionConfig
                {
                    Program = obj.GetString("Program") ?? string.Empty,
                    Args = obj.GetString("Args") ?? string.Empty,
                };

            case "POWERSHELL":
                var encoded = obj.GetString("Script") ?? string.Empty;
                if (TryDecodeUtf16Base64(encoded, out var script))
                {
                    if (!OperatingSystem.IsWindows())
                    {
                        report.Add(MigrationNoteKind.Info, p, "PowerShell actions need PowerShell 7 (pwsh) on this platform.");
                    }

                    return new ShellActionConfig { Shell = "powershell", Script = script };
                }
                report.Add(MigrationNoteKind.Warning, p, "A PowerShell action's script couldn't be decoded; it was kept as-is.");
                return new ShellActionConfig { Shell = "powershell", Script = encoded };

            case "AURASYNC":
                if (profile.Actions.Any(a => a is AuraSyncActionConfig))
                {
                    report.Add(MigrationNoteKind.Unsupported, p, "Only one Aura Sync action per profile is supported (as in v1); the extra one was dropped.");
                    return null;
                }
                return new AuraSyncActionConfig
                {
                    MuteColor = NormalizeColor(obj.GetString("MuteColor"), "#FF572D"),
                    UnmuteColor = NormalizeColor(obj.GetString("UnmuteColor"), "#FF572D"),
                };

            default:
                report.Add(MigrationNoteKind.Unsupported, p, $"Unknown action type '{type}' was dropped.");
                return null;
        }
    }

    private void ImportOverlay(JsonObject? obj, OverlayConfig overlay, MigrationReport report, string p)
    {
        if (obj is null)
        {
            return;
        }

        overlay.Enabled = obj.GetBool("Enabled") ?? false;
        overlay.ShowWhen = obj.GetInt("ShowOnState") switch
        {
            0 => OverlayShowWhen.Unmuted,
            1 => OverlayShowWhen.Muted,
            _ => OverlayShowWhen.Always,
        };
        overlay.Theme = obj.GetInt("Theme") == 1 ? OverlayTheme.Light : OverlayTheme.Dark;
        overlay.Size = obj.GetInt("Size") ?? 48;
        overlay.UseCustomIcons = obj.GetBool("UseCustomIcons") ?? false;

        // v1.3.3 added the activity indicator; older configs get its defaults (enabled, 20%).
        if (obj.Has("ActivityIndicatorThreshold"))
        {
            overlay.ActivityIndicator.Enabled = obj.GetBool("ShowActivityIndicator") ?? true;
            overlay.ActivityIndicator.Threshold = obj.GetInt("ActivityIndicatorThreshold") ?? 20;
        }

        foreach (var node in obj.GetList("Position"))
        {
            if (node is not JsonObject pos)
            {
                continue;
            }

            var x = pos.GetDouble("X") ?? -1;
            var y = pos.GetDouble("Y") ?? -1;
            if (x < 0 || y < 0)
            {
                continue;
            }

            var legacyId = pos.GetString("DisplayId");
            if (x < 1 && y < 1)
            {
                var displayId = legacyId is null ? null : _options.DisplayIdMapper?.Invoke(legacyId) ?? legacyId;
                overlay.Positions.Add(new ScreenPosition { DisplayId = displayId, X = x, Y = y });
            }
            else if (_options.AbsolutePositionConverter?.Invoke((int)x, (int)y) is { } converted)
            {
                overlay.Positions.Add(converted);
            }
            else
            {
                report.Add(MigrationNoteKind.Adjusted, p, $"Overlay position ({x}, {y}) couldn't be matched to a display and was dropped.");
            }
        }
    }

    private void CopyAssets(string legacyPath, MigrationReport report)
    {
        var destination = _options.AssetDestinationDirectory;
        var sourceDir = Path.GetDirectoryName(Path.GetFullPath(legacyPath));
        if (destination is null || sourceDir is null || !Directory.Exists(sourceDir))
        {
            return;
        }

        Copy(SoundNames, SoundExtensions, Path.Combine(destination, "sounds"));
        Copy(IconNames, IconExtensions, Path.Combine(destination, "icons"));

        void Copy(string[] names, string[] extensions, string targetDir)
        {
            foreach (var name in names)
            {
                foreach (var ext in extensions)
                {
                    var source = Path.Combine(sourceDir, name + ext);
                    if (!File.Exists(source))
                    {
                        continue;
                    }

                    var target = Path.Combine(targetDir, name + ext);
                    if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase) || File.Exists(target))
                    {
                        break;
                    }

                    try
                    {
                        Directory.CreateDirectory(targetDir);
                        File.Copy(source, target);
                        report.Add(MigrationNoteKind.Info, null, $"Copied custom file '{name + ext}' to {targetDir}.");
                    }
                    catch (IOException ex)
                    {
                        report.Add(MigrationNoteKind.Warning, null, $"Couldn't copy '{source}': {ex.Message}");
                    }
                    break;
                }
            }
        }
    }

    internal static bool TryDecodeUtf16Base64(string encoded, out string decoded)
    {
        decoded = string.Empty;
        if (string.IsNullOrWhiteSpace(encoded))
        {
            return true;
        }

        try
        {
            var bytes = Convert.FromBase64String(encoded.Trim());
            if (bytes.Length % 2 != 0)
            {
                return false;
            }

            decoded = Encoding.Unicode.GetString(bytes).TrimStart('﻿');
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string NormalizeColor(string? color, string fallback)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return fallback;
        }

        color = color.Trim();
        if (!color.StartsWith('#'))
        {
            color = "#" + color;
        }

        return ColorRegex().IsMatch(color) ? color.ToUpperInvariant() : fallback;
    }

    private static bool IsIni(string text, string path) =>
        path.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) || text.TrimStart().StartsWith('[');

    private static JsonObject ParseJson(string text) =>
        JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
        ?? throw new JsonException("The legacy config isn't a JSON object.");

    /// <summary>Converts the pre-profiles config.ini ([settings] section) into the 1.1 JSON shape.</summary>
    private static JsonObject ReadIni(string text)
    {
        var settings = new JsonObject();
        var inSettings = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
            {
                continue;
            }

            if (line.StartsWith('['))
            {
                inSettings = line.Equals("[settings]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            var eq = line.IndexOf('=');
            if (inSettings && eq > 0)
            {
                settings[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
        }

        settings["ProfileName"] = "Default";
        return new JsonObject
        {
            ["Version"] = "1.0",
            ["DefaultProfile"] = "Default",
            ["Profiles"] = new JsonArray(settings),
        };
    }

    [GeneratedRegex(@"^VMR_(?<type>Strip|Bus)\[(?<index>\d+)\]$", RegexOptions.IgnoreCase)]
    private static partial Regex VoicemeeterRegex();

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorRegex();
}