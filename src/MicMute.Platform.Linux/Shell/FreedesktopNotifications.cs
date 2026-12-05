using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>org.freedesktop.Notifications (all desktops).</summary>
public sealed class FreedesktopNotifications : INotificationService
{
    private uint _lastTransientId;

    public void Notify(string title, string message) => _ = SendAsync(title, message, transient: false, timeoutMs: -1);

    /// <summary>Short-lived notification that replaces the previous one (OSD fallback).</summary>
    public void NotifyTransient(string title, string message, string icon) => _ = SendAsync(title, message, transient: true, timeoutMs: 1500, icon);

    private async Task SendAsync(string title, string message, bool transient, int timeoutMs, string icon = "audio-input-microphone")
    {
        try
        {
            var replaces = transient ? _lastTransientId : 0;
            var id = await Bus.CallAsync("org.freedesktop.Notifications", "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "Notify", "susssasa{sv}i",
                (ref MessageWriter w) =>
                {
                    w.WriteString("MicMute");
                    w.WriteUInt32(replaces);
                    w.WriteString(icon);
                    w.WriteString(title);
                    w.WriteString(message);
                    w.WriteArray(Array.Empty<string>());
                    if (transient)
                    {
                        Bus.WriteOptions(ref w, ("transient", VariantValue.Bool(true)), ("urgency", VariantValue.Byte(0)), ("desktop-entry", VariantValue.String(AppPaths.AppId)));
                    }
                    else
                    {
                        Bus.WriteOptions(ref w, ("desktop-entry", VariantValue.String(AppPaths.AppId)));
                    }

                    w.WriteInt32(timeoutMs);
                }, m => m.GetBodyReader().ReadUInt32()).ConfigureAwait(false);
            if (transient)
            {
                _lastTransientId = id;
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Notify", $"Notification failed: {ex.Message}");
        }
    }
}