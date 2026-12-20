using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Input;

namespace MicMute.App.ViewModels;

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

    /// <summary>The kind of controller whose button was recorded last, so a controller hotkey is shown with its names.</summary>
    GamepadLayout RecordedGamepadLayout { get; }

    /// <summary>MicMute can read game controllers on this system.</summary>
    bool SupportsGamepads { get; }

    /// <summary>Controllers connected now; none while reading them is turned off.</summary>
    IReadOnlyList<GamepadInfo> GetGamepads();

    /// <summary>Raised on the UI thread when a controller connects or disconnects.</summary>
    event Action? GamepadsChanged;

    /// <summary>Reports controller buttons (controller ID, button, down) on the UI thread until disposed.</summary>
    IDisposable WatchGamepadButtons(Action<int, Key, bool> onButton);

    void Save(AppConfig config);

    MicState CurrentState { get; }

    string ActiveProfile { get; }

    event Action? StatusChanged;

    void ToggleMicrophone();

    /// <summary>
    /// Reports the level (0-100) of these microphones on the UI thread until disposed, on the scale
    /// the idle mute and the activity dot use for their thresholds: up to 25 times a second, each
    /// time the loudest reading of any of them since the last report.
    /// </summary>
    IDisposable WatchMicrophoneLevel(IReadOnlyList<DeviceSelector> devices, Action<int> onLevel);

    bool AutostartEnabled { get; }

    bool AutostartElevated { get; }

    bool SupportsElevatedAutostart { get; }

    /// <summary>The desktop has its own on-screen pop-up that MicMute can use.</summary>
    bool HasSystemOsd { get; }

    /// <summary>Why the overlay can't be shown on this desktop right now (GNOME without the extension), or null.</summary>
    string? OverlayUnavailableReason { get; }

    /// <summary>How the overlay falls short on this desktop although it works (an X11 window on Wayland), or null.</summary>
    string? OverlayLimitation { get; }

    /// <summary>Staying above fullscreen games costs them performance here (GNOME), so it's the user's choice.</summary>
    bool OverlayOverFullscreenIsOptional { get; }

    /// <returns>Error message or null.</returns>
    string? SetAutostart(bool enabled, bool elevated);

    IReadOnlyList<PermissionItem> GetPermissions();

    /// <summary>The devices OpenRGB can color, or null when OpenRGB can't be reached.</summary>
    Task<IReadOnlyList<LightingDevice>?> GetLightingDevicesAsync();

    Task<PermissionActionResult> RunPermissionActionAsync(string id);

    void OpenConfigFile();

    /// <summary>Opens the first-run setup again, in place of the settings window.</summary>
    void ShowSetup();

    void OpenUrl(string url);

    void OpenLogs();

    /// <summary>Creates the folder if needed and opens it in the file manager.</summary>
    void OpenFolder(string path);

    /// <summary>Where imported sounds are kept.</summary>
    string SoundsDirectory { get; }

    /// <summary>Where custom overlay icons are kept.</summary>
    string IconsDirectory { get; }

    /// <summary>Shows an open-file dialog.</summary>
    /// <returns>The chosen file, or null if cancelled.</returns>
    Task<string?> PickFileAsync(string title, string fileTypeName, IReadOnlyList<string> patterns);

    /// <summary>The custom file that replaces a built-in sound, or null.</summary>
    string? FindCustomSound(SoundKind kind);

    /// <summary>Copies an audio file into the sounds folder, replacing any earlier one.</summary>
    /// <returns>Error message or null.</returns>
    string? ImportSound(SoundKind kind, string file);

    /// <returns>Error message or null.</returns>
    string? RemoveCustomSound(SoundKind kind);

    void PreviewSound(SoundKind kind, string? customFile, string? device, int volume);

    /// <summary>The custom image that replaces the floating indicator's muted or live icon, or null.</summary>
    string? FindCustomIcon(bool muted);

    /// <summary>Copies an image into the icons folder, replacing any earlier one.</summary>
    /// <returns>Error message or null.</returns>
    string? ImportIcon(bool muted, string file);

    /// <returns>Error message or null.</returns>
    string? RemoveCustomIcon(bool muted);

    Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark);

    /// <summary>Shows the on-screen pop-up as a mute would, with these options, without muting.</summary>
    void PreviewOsd(OsdConfig osd, bool muted);

    /// <summary>
    /// Replaces the config with one imported from a MicMute 1.x config file and reopens the setup on
    /// it. Returns why it failed, or null.
    /// </summary>
    string? ImportLegacyConfig(string path);

    /// <summary>Shown once after a MicMute 1.x import.</summary>
    MigrationReport? TakeMigrationReport();

    /// <summary>Whether MicMute 1.x still runs or starts at sign-in; nothing outside Windows.</summary>
    Task<LegacyAppStatus> GetLegacyAppAsync();

    /// <summary>Closes MicMute 1.x and stops it starting at sign-in. Returns why it couldn't, or null.</summary>
    Task<string?> RetireLegacyAppAsync();

    /// <summary>
    /// MicMute's Microsoft Store page when the Store installed it and keeps it up to date; null for
    /// every other install, which looks for updates itself.
    /// </summary>
    string? StorePageUrl { get; }

    Task<UpdateCheckResult> CheckForUpdatesAsync();

    /// <summary>Downloads the update found by the last check, then restarts into it.</summary>
    /// <returns>An error message; on success MicMute restarts instead of returning.</returns>
    Task<string?> InstallUpdateAsync(Action<int> progress);
}