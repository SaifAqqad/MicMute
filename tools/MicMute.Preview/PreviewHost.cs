using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Migration;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Input;
using MicMute.Core.Runtime;
using RentADeveloper.ResXLocalization;

namespace MicMute.Preview;

/// <summary>Sample data for rendering the settings window without a running app.</summary>
internal sealed class PreviewHost : ISettingsHost
{
    private const string StoreFolder = @"C:\Users\you\AppData\Local\Packages\SaifAlaqqad.MicMute-MicrophoneMuteHotkey_74seyw2pab6k0\LocalState";
    private readonly bool _isWindows;

    /// <summary>For the Microsoft Store listing: the Store build on Windows, at this build's version.</summary>
    public bool Store { get; init; }
    public string Version => Store ? typeof(PreviewHost).Assembly.GetName().Version!.ToString(3) : "2.0.0";
    public string ConfigPath => Store ? StoreFolder + @"\config.json" : "/home/you/.config/micmute/config.json";
    public string PlatformName => Store ? "Windows 11" : "Linux · GNOME";
    public KeyDisplayStyle KeyStyle => KeyDisplayStyle.Default;
    public bool IsWindows { get => _isWindows || Store; init => _isWindows = value; }
    public bool IsLinux => !Store;
    public bool IsMacOS => false;
    public MicState CurrentState => MicState.Muted;
    public string ActiveProfile => "Default";
    public bool AutostartEnabled => true;
    public bool AutostartElevated => false;
    public bool SupportsElevatedAutostart => false;
    public bool HasSystemOsd => true;
    /// <summary>For the website docs: leaves out notices that only apply to GNOME.</summary>
    public bool Docs { get; init; }
    public string? OverlayUnavailableReason => Docs || Store ? null : Localizer.Current.Get(StringsKeys.overlay_gnomeNeedsExtension);
    public string? OverlayLimitation => null;
    public bool OverlayOverFullscreenIsOptional => true;
    public event Action? StatusChanged { add { } remove { } }
    public IReadOnlyList<DeviceOption> GetMicrophoneOptions() =>
    [
        new(DeviceSelector.Default, "Default microphone"),
        new(DeviceSelector.All, "All microphones"),
        new(DeviceSelector.Named("Headset Microphone (Razer Barracuda X)"), "Headset Microphone (Razer Barracuda X)"),
        new(DeviceSelector.Named("AmazonBasics Desktop Mini Mic"), "AmazonBasics Desktop Mini Mic"),
    ];
    public IReadOnlyList<string> GetOutputDevices() => ["Speakers (Realtek Audio)", "Headphones"];
    public IReadOnlyList<AppOption> GetRunningApps(bool includeBackground) => [new("discord", "Discord"), new("firefox", "Firefox"), new("steam", "Steam"), new("code", "Visual Studio Code")];
    public string? ExplainUnsupported(HotkeyDefinition hotkey) => null;
    public IDisposable StartRecording(Action<Key, bool> onKey) => new DisposableAction(() => { });
    public GamepadLayout RecordedGamepadLayout => GamepadLayout.PlayStation;
    public bool SupportsGamepads => true;
    /// <summary>Renders the controllers page with nothing plugged in.</summary>
    public bool NoGamepads { get; init; }
    public IReadOnlyList<GamepadInfo> GetGamepads() => NoGamepads ? [] :
        [new(1, "DualSense Wireless Controller", "054c:0ce6", GamepadLayout.PlayStation), new(2, "Xbox Wireless Controller", "045e:0b13", GamepadLayout.Xbox)];
    public event Action? GamepadsChanged { add { } remove { } }

    /// <summary>R1 + Cross held on the DualSense, so the page shows a chord lighting up.</summary>
    public IDisposable WatchGamepadButtons(Action<int, Key, bool> onButton)
    {
        onButton(1, Key.GamepadRightShoulder, true);
        onButton(1, Key.GamepadSouth, true);
        return new DisposableAction(() => { });
    }

    public void Save(AppConfig config) { }
    public void ToggleMicrophone() { }

    /// <summary>A steady level, so the level bars show in the screenshots.</summary>
    public IDisposable WatchMicrophoneLevel(IReadOnlyList<DeviceSelector> devices, Action<int> onLevel)
    {
        onLevel(35);
        return new Core.Runtime.DisposableAction(() => { });
    }
    public string? SetAutostart(bool enabled, bool elevated) => null;
    public IReadOnlyList<PermissionItem> GetPermissions() =>
    [
        new("input", "Hotkeys: Desktop shortcuts", "Using your desktop's global shortcuts", PermissionStatus.Ok),
        new("evdev", "Direct input access", "Lets every hotkey work on Wayland, including single modifiers and mouse buttons.", PermissionStatus.Recommended, "Grant access"),
        new("gnome-extension", "MicMute GNOME extension", "Adds GNOME's own OSD, an overlay above fullscreen apps and linked-app detection on Wayland.", PermissionStatus.Recommended, "Install", "gnome-extension-local", "Install directly", "Install gets it from GNOME Extensions and starts it right away. Install directly uses the copy that comes with MicMute, which always matches this version, but it only starts after you log out and back in, and so does each update."),
        new("tray", "Tray icon", "Your panel shows MicMute's tray icon.", PermissionStatus.Ok),
        new("openrgb", "OpenRGB", "Start OpenRGB with its SDK server enabled to use RGB lighting actions.", PermissionStatus.Info, "Get OpenRGB"),
    ];
    public Task<IReadOnlyList<LightingDevice>?> GetLightingDevicesAsync() => Task.FromResult<IReadOnlyList<LightingDevice>?>(
    [
        new("Corsair K70 RGB PRO", LightingDeviceKind.Keyboard, ["Keyboard", "Logo", "Media keys"]),
        new("Logitech G502 HERO", LightingDeviceKind.Mouse, ["Logo", "DPI indicator"]),
        new("ASUS ROG STRIX B550-F", LightingDeviceKind.Component, ["Aura Mainboard", "Aura Addressable 1"]),
        new("Razer Barracuda X", LightingDeviceKind.Headset, ["Earcups"]),
    ]);
    public Task<PermissionActionResult> RunPermissionActionAsync(string id) => Task.FromResult(PermissionActionResult.None);
    public void OpenConfigFile() { }
    public void ShowSetup() { }
    public void OpenUrl(string url) { }
    public void OpenLogs() { }
    public void OpenFolder(string path) { }
    public string SoundsDirectory => Store ? StoreFolder + @"\sounds" : "/home/you/.config/micmute/sounds";
    public string IconsDirectory => Store ? StoreFolder + @"\icons" : "/home/you/.config/micmute/icons";
    public Task<string?> PickFileAsync(string title, string fileTypeName, IReadOnlyList<string> patterns) => Task.FromResult<string?>(null);
    public string? FindCustomSound(SoundKind kind) => kind == SoundKind.Mute ? SoundsDirectory + (Store ? @"\mute.ogg" : "/mute.ogg") : null;
    public string? ImportSound(SoundKind kind, string file) => null;
    public string? RemoveCustomSound(SoundKind kind) => null;
    public void PreviewSound(SoundKind kind, string? customFile, string? device, int volume) { }
    public string? FindCustomIcon(bool muted) => null;
    public string? ImportIcon(bool muted, string file) => null;
    public string? RemoveCustomIcon(bool muted) => null;
    public Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark) => Task.FromResult<ScreenPosition?>(null);

    public void PreviewOsd(OsdConfig osd, bool muted) { }
    /// <summary>A 1.x import to report, once.</summary>
    public MigrationReport? Migration { get; set; }
    public string? ImportLegacyConfig(string path) => null;

    /// <summary>What is left of MicMute 1.x, for the setup's notice after an import on Windows.</summary>
    public LegacyAppStatus LegacyApp { get; set; }

    public Task<LegacyAppStatus> GetLegacyAppAsync() => Task.FromResult(LegacyApp);

    public Task<string?> RetireLegacyAppAsync() => Task.FromResult<string?>(null);
    public MigrationReport? TakeMigrationReport()
    {
        var report = Migration;
        Migration = null;
        return report;
    }
    public string? StorePageUrl => Store ? "ms-windows-store://pdp/?ProductId=9N4QRR052KGZ" : null;

    public Task<UpdateCheckResult> CheckForUpdatesAsync() => Task.FromResult(new UpdateCheckResult("MicMute 2.0.1 is available.", CanInstall: true));
    public Task<string?> InstallUpdateAsync(Action<int> progress) => Task.FromResult<string?>(null);
}