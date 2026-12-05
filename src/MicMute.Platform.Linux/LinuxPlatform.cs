using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Gnome;
using MicMute.Platform.Linux.Input;
using MicMute.Platform.Linux.Shell;

namespace MicMute.Platform.Linux;

/// <summary>Builds <see cref="PlatformServices"/> for the current Linux session.</summary>
public static class LinuxPlatform
{
    private const string Source = "Linux";

    public static async Task<LinuxPlatformResult> CreateAsync(AppConfig config, LinuxPlatformOptions options)
    {
        Log.Info(Source, $"Desktop: {LinuxSession.Desktop}, {(LinuxSession.IsWayland ? "Wayland" : LinuxSession.IsX11 ? "X11" : "no display")}{(LinuxSession.IsFlatpak ? ", Flatpak" : string.Empty)}");

        var audio = new PulseAudioBackend();
        var dbus = new MicMuteDBusService(options.Execute, options.Status);
        await dbus.StartAsync().ConfigureAwait(false);

        await GnomeShellExtension.StartAsync().ConfigureAwait(false);

        var theme = new PortalTheme();
        await theme.StartAsync().ConfigureAwait(false);
        if (LinuxSession.Desktop == LinuxDesktop.Gnome)
        {
            await WindowButtonLayout.LoadAsync().ConfigureAwait(false);
        }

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

        return new LinuxPlatformResult { Services = services, DBus = dbus, Audio = audio };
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
        {
            return EvdevInputBackend.HasAccess() ? new EvdevInputBackend() : new X11InputBackend();
        }

        if (EvdevInputBackend.HasAccess())
        {
            return new EvdevInputBackend();
        }

        if (await PortalShortcutsBackend.IsAvailableAsync().ConfigureAwait(false))
        {
            return new PortalShortcutsBackend();
        }

        return new EvdevInputBackend(); // reports NeedsPermission so the UI can offer access
    }
}