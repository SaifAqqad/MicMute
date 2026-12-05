using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Gnome;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>
/// OSD: the desktop's own OSD where possible (KDE Plasma osdService, GNOME via the MicMute Shell
/// extension), otherwise a custom OSD window supplied by the app (X11/layer-shell), otherwise a
/// transient notification.
/// </summary>
public sealed class LinuxOsd(FreedesktopNotifications notifications, IOsdService? customOsd) : IOsdService
{
    private bool? _kde;

    public bool HasSystemOsd => KdeAvailable || GnomeShellExtension.IsAvailable;

    private bool KdeAvailable => _kde ??= LinuxSession.Desktop == LinuxDesktop.Kde && Bus.HasOwnerAsync("org.kde.plasmashell").GetAwaiter().GetResult();

    public void Show(OsdRequest request)
    {
        var icon = request.Accent switch
        {
            OsdAccent.Muted => "microphone-sensitivity-muted-symbolic",
            OsdAccent.Unmuted => "audio-input-microphone-symbolic",
            _ => "audio-input-microphone-symbolic",
        };

        if (request.Options.UseSystemOsd || customOsd is null)
        {
            if (KdeAvailable)
            {
                _ = Bus.CallAsync("org.kde.plasmashell", "/org/kde/osdService", "org.kde.osdService", "showText", "ss", (ref MessageWriter w) =>
                {
                    w.WriteString(icon.Replace("-symbolic", string.Empty, StringComparison.Ordinal));
                    w.WriteString(request.Text);
                }).ContinueWith(t => Log.Debug("Osd", $"KDE OSD failed: {t.Exception?.GetBaseException().Message}"), TaskContinuationOptions.OnlyOnFaulted);
                return;
            }
            if (GnomeShellExtension.IsAvailable)
            {
                GnomeShellExtension.ShowOsd(icon, request.Text);
                return;
            }
        }

        if (customOsd is not null)
        {
            customOsd.Show(request);
        }
        else
        {
            notifications.NotifyTransient("MicMute", request.Text, icon);
        }
    }

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) =>
        customOsd?.PickPositionAsync(current, darkTheme) ?? Task.FromResult<ScreenPosition?>(null);

    public void Dispose() => customOsd?.Dispose();
}