using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux;

/// <summary>Builds <see cref="PlatformServices"/> for the current Linux session.</summary>
public static class LinuxPlatform
{
    private const string Source = "Linux";

    public sealed class Options
    {
        /// <summary>Runs a command on the core thread (DBus control service).</summary>
        public required Func<CommandRequest, CommandResponse> Execute { get; init; }

        /// <summary>Current status snapshot (DBus properties).</summary>
        public required Func<StatusSnapshot> Status { get; init; }

        /// <summary>App-drawn OSD window (X11 / custom position); null to use notifications.</summary>
        public IOsdService? CustomOsd { get; init; }

        /// <summary>App-drawn overlay window for X11 sessions.</summary>
        public IOverlayService? X11Overlay { get; init; }
    }

    public sealed class Result
    {
        public required PlatformServices Services { get; init; }

        public required MicMuteDBusService DBus { get; init; }

        public required PulseAudioBackend Audio { get; init; }
    }

    public static async Task<Result> CreateAsync(AppConfig config, Options options)
    {
        Log.Info(Source, $"Desktop: {LinuxSession.Desktop}, {(LinuxSession.IsWayland ? "Wayland" : LinuxSession.IsX11 ? "X11" : "no display")}{(LinuxSession.IsFlatpak ? ", Flatpak" : string.Empty)}");

        var audio = new PulseAudioBackend();
        var dbus = new MicMuteDBusService(options.Execute, options.Status);
        await dbus.StartAsync().ConfigureAwait(false);

        await GnomeShellExtension.StartAsync().ConfigureAwait(false);

        var theme = new PortalTheme();
        await theme.StartAsync().ConfigureAwait(false);

        var tray = new StatusNotifierTray();
        await tray.StartAsync().ConfigureAwait(false);

        var windows = new LinuxWindowTracker(dbus);
        await windows.StartAsync().ConfigureAwait(false);

        var notifications = new FreedesktopNotifications();
        var input = await CreateInputAsync(config.Hotkeys.LinuxBackend).ConfigureAwait(false);

        IOverlayService? overlay = LinuxSession.Desktop == LinuxDesktop.Gnome && LinuxSession.IsWayland
            ? new GnomeExtensionOverlay()
            : options.X11Overlay;

        var services = new PlatformServices
        {
            Name = "Linux",
            Audio = audio,
            Input = input,
            Tray = tray,
            Osd = new LinuxOsd(notifications, options.CustomOsd),
            Overlay = overlay,
            Windows = windows,
            Idle = new LinuxIdle(() => input as IIdleService),
            Sound = new PulseSoundPlayer(audio),
            Notifications = notifications,
            Autostart = new XdgAutostart(),
            Theme = theme,
        };

        return new Result { Services = services, DBus = dbus, Audio = audio };
    }

    /// <summary>The input backend for the configured hotkey method (Auto picks per session).</summary>
    public static async Task<IInputBackend> CreateInputAsync(LinuxHotkeyBackend backend)
    {
        switch (backend)
        {
            case LinuxHotkeyBackend.Evdev:
                return new EvdevInputBackend();
            case LinuxHotkeyBackend.Portal:
                return new PortalShortcutsBackend();
            case LinuxHotkeyBackend.X11 when X11InputBackend.IsAvailable():
                return new X11InputBackend();
            case LinuxHotkeyBackend.None:
                return new NullInputBackend();
        }

        // Auto
        if (LinuxSession.IsX11 && X11InputBackend.IsAvailable())
            return EvdevInputBackend.HasAccess() ? new EvdevInputBackend() : new X11InputBackend();
        if (EvdevInputBackend.HasAccess())
            return new EvdevInputBackend();
        if (await PortalShortcutsBackend.IsAvailableAsync().ConfigureAwait(false))
            return new PortalShortcutsBackend();
        return new EvdevInputBackend(); // reports NeedsPermission so the UI can offer access
    }
}

/// <summary>"None": hotkeys come only from CLI/DBus commands bound in the desktop's own settings.</summary>
public sealed class NullInputBackend : IInputBackend
{
    public string Name => "Commands only";

    public InputCapabilities Capabilities => InputCapabilities.None;

    public InputBackendStatus Status => InputBackendStatus.Running;

    public string? StatusMessage => "MicMute isn't listening for keys; bind `micmute` commands in your desktop's keyboard settings.";

    public event Action? StatusChanged
    {
        add { }
        remove { }
    }

    public void Start(Core.Hotkeys.HotkeyEngine engine)
    {
    }

    public void Stop()
    {
    }

    public void Dispose()
    {
    }
}
