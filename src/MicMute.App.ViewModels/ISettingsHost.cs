using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.ViewModels;

public sealed record DeviceOption(DeviceSelector Selector, string DisplayName, string? Detail = null)
{
    public override string ToString() => DisplayName;
}

public sealed record AppOption(string Match, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public enum PermissionStatus
{
    Ok,
    Recommended,
    Required,
    Info,
}

/// <summary>One row of the Permissions &amp; integrations page.</summary>
public sealed record PermissionItem(string Id, string Title, string Description, PermissionStatus Status, string? ActionText = null);

/// <summary>What the settings UI needs from the running app (implemented by the app host).</summary>
public interface ISettingsHost
{
    string Version { get; }

    string ConfigPath { get; }

    string PlatformName { get; }

    KeyDisplayStyle KeyStyle { get; }

    bool IsWindows { get; }

    bool IsLinux { get; }

    bool IsMacOS { get; }

    /// <summary>Microphone picker entries: Default, All Microphones, devices, Voicemeeter strips/buses.</summary>
    IReadOnlyList<DeviceOption> GetMicrophoneOptions();

    IReadOnlyList<string> GetOutputDevices();

    IReadOnlyList<AppOption> GetRunningApps(bool includeBackground);

    /// <summary>Why the active hotkey method can't do this hotkey, or null.</summary>
    string? ExplainUnsupported(HotkeyDefinition hotkey);

    /// <summary>Starts capturing raw keys (they're blocked from other apps). Dispose to stop.</summary>
    IDisposable StartRecording(Action<Key, bool> onKey);

    void Save(AppConfig config);

    MicState CurrentState { get; }

    string ActiveProfile { get; }

    event Action? StatusChanged;

    void ToggleMicrophone();

    bool AutostartEnabled { get; }

    bool AutostartElevated { get; }

    bool SupportsElevatedAutostart { get; }

    /// <returns>Error message or null.</returns>
    string? SetAutostart(bool enabled, bool elevated);

    IReadOnlyList<PermissionItem> GetPermissions();

    Task RunPermissionActionAsync(string id);

    void OpenConfigFile();

    void OpenUrl(string url);

    void OpenLogs();

    Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark);

    /// <summary>Shown once after a MicMute 1.x import.</summary>
    MigrationReport? TakeMigrationReport();

    Task<string?> CheckForUpdatesAsync();
}
