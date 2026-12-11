using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Shell;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Gnome;

/// <summary>
/// Client for the optional MicMute GNOME Shell extension (micmute@saifaqqad.github.io), which gives
/// GNOME a real OSD, an always-on-top overlay and focus/window reporting that Wayland doesn't
/// expose to apps. The extension owns <see cref="ServiceName"/> while enabled.
/// </summary>
public static partial class GnomeShellExtension
{
    public const string Uuid = "micmute@saifaqqad.github.io";
    public const string ServiceName = "io.github.SaifAqqad.MicMute.Shell";
    public const string ObjectPath = "/io/github/SaifAqqad/MicMute/Shell";
    public const string Interface = "io.github.SaifAqqad.MicMute.Shell";

    private static volatile bool Available;

    /// <summary>The last value sent, null after the extension (re)appears: a new one starts on top.</summary>
    private static bool? SentOverFullscreen;
    private static IDisposable? NameWatch;

    public static bool IsAvailable => Available;

    public static event Action? AvailabilityChanged;

    /// <summary>Raised when the overlay was dragged (relative x, y) on GNOME.</summary>
    public static event Action<double, double>? OverlayMoved;

    public static async Task StartAsync()
    {
        if (LinuxSession.Desktop != LinuxDesktop.Gnome)
        {
            return;
        }

        RefreshLocalInstall();
        Available = await Bus.HasOwnerAsync(ServiceName).ConfigureAwait(false);
        Log.Info("Gnome", Available ? "MicMute GNOME Shell extension is active" : "MicMute GNOME Shell extension isn't installed or enabled");
        NameWatch = await Bus.WatchSignalAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameOwnerChanged", m =>
        {
            var reader = m.GetBodyReader();
            if (reader.ReadString() != ServiceName)
            {
                return;
            }

            reader.ReadString();
            var available = reader.ReadString().Length > 0;
            if (available == Available)
            {
                return;
            }

            Available = available;
            SentOverFullscreen = null;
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

    /// <summary>
    /// Whether the overlay stays above fullscreen games. A separate call so extensions from before it
    /// existed keep working (they reject it and stay on top). Only sent when it changes.
    /// </summary>
    public static void SetOverlayOverFullscreen(bool overFullscreen)
    {
        if (SentOverFullscreen == overFullscreen)
        {
            return;
        }

        SentOverFullscreen = overFullscreen;
        Call("SetOverlayOverFullscreen", "b", (ref MessageWriter w) => w.WriteBool(overFullscreen));
    }

    /// <summary>
    /// Seconds left before the idle mute, drawn on the overlay; 0 removes it. A separate call so
    /// extensions from before it existed keep working (they reject it and show no countdown).
    /// </summary>
    public static void SetOverlayCountdown(int seconds) =>
        Call("SetOverlayCountdown", "i", (ref MessageWriter w) => w.WriteInt32(seconds));

    /// <summary>Asks GNOME to enable the extension (after it was installed from extensions.gnome.org).</summary>
    public static Task<bool> EnableAsync() =>
        Bus.CallAsync("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions", "EnableExtension", "s",
            (ref MessageWriter w) => w.WriteString(Uuid), m => m.GetBodyReader().ReadBool());

    /// <summary>Opens GNOME's own install dialog for the extension from extensions.gnome.org.</summary>
    /// <returns>True when the user went through with it; false when they canceled the dialog.</returns>
    public static async Task<bool> InstallAsync() =>
        await InstallRemoteAsync().ConfigureAwait(false) == "successful";

    private static Task<string> InstallRemoteAsync() =>
        Bus.CallAsync("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions", "InstallRemoteExtension", "s",
            (ref MessageWriter w) => w.WriteString(Uuid), m => m.GetBodyReader().ReadString());

    private static void Call(string method, string signature, BodyWriter body)
    {
        if (!Available)
        {
            return;
        }

        _ = Bus.CallAsync(ServiceName, ObjectPath, Interface, method, signature, body)
            .ContinueWith(t => Log.Debug("Gnome", $"{method} failed: {t.Exception?.GetBaseException().Message}"), TaskContinuationOptions.OnlyOnFaulted);
    }

    public static void Stop() => NameWatch?.Dispose();
}