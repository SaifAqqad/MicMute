using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

/// <summary>
/// Client for the optional MicMute GNOME Shell extension (micmute@saifaqqad.github.io), which gives
/// GNOME a real OSD, an always-on-top overlay and focus/window reporting that Wayland doesn't
/// expose to apps. The extension owns <see cref="ServiceName"/> while enabled.
/// </summary>
public static class GnomeShellExtension
{
    public const string Uuid = "micmute@saifaqqad.github.io";
    public const string ServiceName = "io.github.SaifAqqad.MicMute.Shell";
    public const string ObjectPath = "/io/github/SaifAqqad/MicMute/Shell";
    public const string Interface = "io.github.SaifAqqad.MicMute.Shell";

    private static volatile bool s_available;
    private static IDisposable? s_watch;

    public static bool IsAvailable => s_available;

    public static event Action? AvailabilityChanged;

    /// <summary>Raised when the overlay was dragged (relative x, y) on GNOME.</summary>
    public static event Action<double, double>? OverlayMoved;

    public static async Task StartAsync()
    {
        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
            return;
        s_available = await Bus.HasOwnerAsync(ServiceName).ConfigureAwait(false);
        Log.Info("Gnome", s_available ? "MicMute GNOME Shell extension is active" : "MicMute GNOME Shell extension isn't installed or enabled");
        s_watch = await Bus.WatchSignalAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameOwnerChanged", m =>
        {
            var reader = m.GetBodyReader();
            if (reader.ReadString() != ServiceName)
                return;
            reader.ReadString();
            var available = reader.ReadString().Length > 0;
            if (available == s_available)
                return;
            s_available = available;
            AvailabilityChanged?.Invoke();
        }).ConfigureAwait(false);
        await Bus.WatchSignalAsync(ServiceName, ObjectPath, Interface, "OverlayMoved", m =>
        {
            var reader = m.GetBodyReader();
            OverlayMoved?.Invoke(reader.ReadDouble(), reader.ReadDouble());
        }).ConfigureAwait(false);
    }

    public static void ShowOsd(string icon, string text) =>
        Call("ShowOsd", "ss", (ref MessageWriter w) =>
        {
            w.WriteString(icon);
            w.WriteString(text);
        });

    /// <param name="state">"muted", "unmuted" or "hidden".</param>
    public static void SetOverlay(string state, bool active, int size, bool lightTheme, double x, double y, bool locked, string? muteIcon, string? unmuteIcon) =>
        Call("SetOverlay", "sbibddbss", (ref MessageWriter w) =>
        {
            w.WriteString(state);
            w.WriteBool(active);
            w.WriteInt32(size);
            w.WriteBool(lightTheme);
            w.WriteDouble(x);
            w.WriteDouble(y);
            w.WriteBool(locked);
            w.WriteString(muteIcon ?? string.Empty);
            w.WriteString(unmuteIcon ?? string.Empty);
        });

    /// <summary>Asks GNOME to enable the extension (after it was installed from extensions.gnome.org).</summary>
    public static Task<bool> EnableAsync() =>
        Bus.CallAsync("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions", "EnableExtension", "s",
            (ref MessageWriter w) => w.WriteString(Uuid), m => m.GetBodyReader().ReadBool());

    /// <summary>Opens GNOME's own install dialog for the extension from extensions.gnome.org.</summary>
    public static Task InstallAsync() =>
        Bus.CallAsync("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions", "InstallRemoteExtension", "s",
            (ref MessageWriter w) => w.WriteString(Uuid), m => m.GetBodyReader().ReadString());

    private static void Call(string method, string signature, BodyWriter body)
    {
        if (!s_available)
            return;
        _ = Bus.CallAsync(ServiceName, ObjectPath, Interface, method, signature, body)
            .ContinueWith(t => Log.Debug("Gnome", $"{method} failed: {t.Exception?.GetBaseException().Message}"), TaskContinuationOptions.OnlyOnFaulted);
    }

    public static void Stop() => s_watch?.Dispose();
}

/// <summary>Overlay rendered by the GNOME Shell extension (GNOME Wayland has no other always-on-top surface).</summary>
public sealed class GnomeExtensionOverlay : IOverlayService
{
    private OverlayConfig? _config;
    private MicState _state;
    private bool _active;
    private bool _visible;
    private bool _locked = true;
    private string? _muteIcon;
    private string? _unmuteIcon;

    public GnomeExtensionOverlay()
    {
        GnomeShellExtension.OverlayMoved += OnMoved;
        GnomeShellExtension.AvailabilityChanged += Push;
    }

    public bool IsSupported => GnomeShellExtension.IsAvailable;

    public string? UnsupportedReason => IsSupported ? null : "On GNOME, the overlay needs the MicMute GNOME Shell extension (Settings ▸ Permissions).";

    public event Action? PositionsChanged;

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon)
    {
        _config = config;
        _state = state;
        _muteIcon = customMuteIcon;
        _unmuteIcon = customUnmuteIcon;
        _visible = true;
        Push();
    }

    public void Hide()
    {
        _visible = false;
        _config = null;
        GnomeShellExtension.SetOverlay("hidden", false, 0, false, 0, 0, true, null, null);
    }

    public void SetState(MicState state)
    {
        _state = state;
        Push();
    }

    public void SetActivity(bool active)
    {
        _active = active;
        Push();
    }

    public void ToggleVisible()
    {
        if (_config is null)
            return;
        _visible = !_visible;
        Push();
    }

    public void ToggleLock()
    {
        _locked = !_locked;
        _visible = true;
        Push();
    }

    private void Push()
    {
        if (_config is not { } config)
            return;
        var shown = _visible && (!_locked || config.ShowWhen == OverlayShowWhen.Always
            || (config.ShowWhen == OverlayShowWhen.Muted) == (_state == MicState.Muted));
        var position = config.Positions.FirstOrDefault() ?? new ScreenPosition { X = 0.96, Y = 0.05 };
        GnomeShellExtension.SetOverlay(
            shown ? (_state == MicState.Muted ? "muted" : "unmuted") : "hidden",
            _active && config.ActivityIndicator.Enabled && _state == MicState.Online,
            config.Size, config.Theme == OverlayTheme.Light, position.X, position.Y, _locked, _muteIcon, _unmuteIcon);
    }

    private void OnMoved(double x, double y)
    {
        if (_config is null)
            return;
        var first = _config.Positions.FirstOrDefault(p => p.DisplayId is null or "gnome-primary");
        if (first is null)
        {
            first = new ScreenPosition { DisplayId = "gnome-primary" };
            _config.Positions.Insert(0, first);
        }
        first.X = x;
        first.Y = y;
        PositionsChanged?.Invoke();
    }

    public void Dispose()
    {
        GnomeShellExtension.OverlayMoved -= OnMoved;
        GnomeShellExtension.AvailabilityChanged -= Push;
    }
}
