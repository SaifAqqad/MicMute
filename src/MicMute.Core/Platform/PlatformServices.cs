using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Platform;

/// <summary>Everything a platform provides. Unsupported services are null.</summary>
public sealed class PlatformServices
{
    public required string Name { get; init; }

    public required IAudioBackend Audio { get; init; }

    public required IInputBackend Input { get; set; }

    /// <summary>Game controllers, read beside <see cref="Input"/>.</summary>
    public IGamepadService? Gamepads { get; init; }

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