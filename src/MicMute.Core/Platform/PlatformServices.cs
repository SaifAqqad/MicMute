using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

public enum MicState
{
    Unavailable = -1,
    Online = 0,
    Muted = 1,
}

// ------------------------------------------------------------------ Input

[Flags]
public enum InputCapabilities
{
    None = 0,
    ModifierOnly = 1,
    SidedModifiers = 2,
    MouseButtons = 4,
    Suppression = 8,
    KeyRelease = 16,

    /// <summary>The desktop owns the key binding (portal); MicMute can only suggest keys.</summary>
    DesktopBound = 32,

    All = ModifierOnly | SidedModifiers | MouseButtons | Suppression | KeyRelease,
}

public enum InputBackendStatus
{
    Stopped,
    Running,

    /// <summary>Needs a permission the user hasn't granted (macOS Accessibility, Linux /dev/input).</summary>
    NeedsPermission,

    Failed,
}

/// <summary>Delivers keyboard/mouse input to the <see cref="HotkeyEngine"/>.</summary>
public interface IInputBackend : IDisposable
{
    string Name { get; }

    InputCapabilities Capabilities { get; }

    InputBackendStatus Status { get; }

    string? StatusMessage { get; }

    event Action? StatusChanged;

    /// <summary>Starts feeding <paramref name="engine"/>. Desktop-bound backends read its registrations.</summary>
    void Start(HotkeyEngine engine);

    void Stop();

    /// <summary>Why a hotkey can't work with this backend, or null if it can.</summary>
    string? ExplainUnsupported(HotkeyDefinition hotkey)
    {
        if (hotkey.IsModifierOnly && !Capabilities.HasFlag(InputCapabilities.ModifierOnly))
            return "Single-modifier hotkeys aren't supported by this hotkey method.";
        if (hotkey.Keys.Any(KeyInfo.IsMouseButton) && !Capabilities.HasFlag(InputCapabilities.MouseButtons))
            return "Mouse-button hotkeys aren't supported by this hotkey method.";
        if (!hotkey.Passthrough && !Capabilities.HasFlag(InputCapabilities.Suppression) && !Capabilities.HasFlag(InputCapabilities.DesktopBound))
            return "Blocking hotkeys (passthrough off) need extra access with this hotkey method; it will act as passthrough.";
        return null;
    }
}

// ------------------------------------------------------------------ Tray / menu bar

public sealed class TrayMenuItem
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public bool Enabled { get; init; } = true;

    public bool? Checked { get; init; }

    /// <summary>Radio-style check (profiles).</summary>
    public bool Radio { get; init; }

    public bool IsSeparator { get; init; }

    public bool IsDefault { get; init; }

    /// <summary>macOS Option-key alternate / Windows Shift-click variant.</summary>
    public TrayMenuItem? Alternate { get; init; }

    public IReadOnlyList<TrayMenuItem>? Children { get; init; }

    public static TrayMenuItem Separator() => new() { Id = "-", Text = string.Empty, IsSeparator = true };
}

public sealed record TrayState(MicState? State, string Tooltip, IReadOnlyList<TrayMenuItem> Menu, bool ClickToggles);

public interface ITrayService : IDisposable
{
    bool IsAvailable { get; }

    void Update(TrayState state);

    /// <summary>Menu item activated. <c>alternate</c> = Shift (Windows) / Option (macOS) held or alternate item chosen.</summary>
    event Action<string, bool>? ItemInvoked;

    /// <summary>Primary click on the icon (toggle when <see cref="TrayState.ClickToggles"/>).</summary>
    event Action? Activated;
}

// ------------------------------------------------------------------ OSD / overlay

public enum OsdAccent
{
    Info,
    Muted,
    Unmuted,
}

public sealed record OsdRequest(string Text, OsdAccent Accent, MicState? State, OsdConfig Options, bool DarkTheme);

public interface IOsdService : IDisposable
{
    /// <summary>True when the desktop has its own OSD that MicMute can use (KDE Plasma, GNOME extension).</summary>
    bool HasSystemOsd { get; }

    void Show(OsdRequest request);

    /// <summary>Shows a draggable OSD to pick a position; completes with the chosen position or null if cancelled.</summary>
    Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme);
}

public interface IOverlayService : IDisposable
{
    bool IsSupported { get; }

    string? UnsupportedReason { get; }

    void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon);

    void Hide();

    void SetState(MicState state);

    void SetActivity(bool active);

    void ToggleVisible();

    void ToggleLock();

    /// <summary>The user dragged the overlay (positions list updated in the config object).</summary>
    event Action? PositionsChanged;
}

// ------------------------------------------------------------------ Apps / windows / idle

public sealed record AppInfo(string ProcessName, int ProcessId)
{
    public string? Path { get; init; }

    public string? Title { get; init; }

    /// <summary>File description (Windows) / bundle name (macOS) / desktop-file Name (Linux).</summary>
    public string? Description { get; init; }

    /// <summary>macOS bundle ID, Wayland app_id or desktop-file ID.</summary>
    public string? AppId { get; init; }

    public bool IsElevated { get; init; }

    public bool Matches(AppMatcher matcher) =>
        matcher.IsMatch(ProcessName) || matcher.IsMatch(AppId) || matcher.IsMatch(System.IO.Path.GetFileName(Path));
}

public interface IWindowTracker : IDisposable
{
    bool CanTrackForeground { get; }

    /// <summary>Raised (any thread) when the foreground app changes.</summary>
    event Action<AppInfo?>? ForegroundChanged;

    AppInfo? GetForegroundApp();

    /// <summary>Apps with a visible, non-minimized window (or every process when <paramref name="includeBackground"/>).</summary>
    IReadOnlyList<AppInfo> GetRunningApps(bool includeBackground);

    bool IsForegroundFullscreen();
}

public interface IIdleService
{
    /// <summary>Time since the last physical keyboard/mouse input, or null if unknown.</summary>
    TimeSpan? GetIdleTime();
}

// ------------------------------------------------------------------ Misc

public enum SoundKind
{
    Mute,
    Unmute,
    PttOn,
    PttOff,
}

public interface ISoundPlayer : IDisposable
{
    /// <summary>Plays a built-in sound or a custom file on the device whose name contains <paramref name="device"/>.</summary>
    void Play(SoundKind kind, string? customFile, string? device, int volume);

    /// <summary>Plays silence once so the first real sound doesn't pop (v1 "warm-up").</summary>
    void Prepare(string? device);
}

public interface INotificationService
{
    void Notify(string title, string message);
}

public interface IAutostartService
{
    bool IsEnabled { get; }

    bool SupportsElevated { get; }

    bool IsElevated { get; }

    /// <returns>Error message, or null on success.</returns>
    string? SetEnabled(bool enabled, bool elevated, string arguments);
}

public interface IThemeService
{
    /// <summary>Apps use dark mode.</summary>
    bool IsDark { get; }

    /// <summary>The taskbar/menu bar/panel is dark (tray icon color).</summary>
    bool IsSystemDark { get; }

    event Action? Changed;
}

/// <summary>Runs external processes for actions (replaceable for tests).</summary>
public interface IProcessLauncher
{
    /// <returns>Exit code, or null if it couldn't be started or timed out.</returns>
    Task<int?> RunAsync(string fileName, IReadOnlyList<string> arguments, string? rawArguments, IReadOnlyDictionary<string, string> environment, string? standardInput, TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>Everything a platform provides. Unsupported services are null.</summary>
public sealed class PlatformServices
{
    public required string Name { get; init; }

    public required IAudioBackend Audio { get; init; }

    public required IInputBackend Input { get; set; }

    public ITrayService? Tray { get; init; }

    public IOsdService? Osd { get; init; }

    public IOverlayService? Overlay { get; init; }

    public IWindowTracker? Windows { get; init; }

    public IIdleService? Idle { get; init; }

    public ISoundPlayer? Sound { get; init; }

    public INotificationService? Notifications { get; init; }

    public IAutostartService? Autostart { get; init; }

    public IThemeService? Theme { get; init; }

    public IProcessLauncher Processes { get; init; } = new DefaultProcessLauncher();

    /// <summary>Extra microphone target providers (e.g. Voicemeeter).</summary>
    public List<IMicrophoneTargetProvider> TargetProviders { get; } = [];

    /// <summary>Lighting integrations (Aura Sync, OpenRGB).</summary>
    public List<ILightingService> Lighting { get; } = [];
}
