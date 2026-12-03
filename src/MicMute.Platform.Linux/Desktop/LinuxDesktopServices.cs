using System.Text;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

public enum LinuxDesktop
{
    Unknown,
    Gnome,
    Kde,
    Cinnamon,
    Xfce,
    Mate,
    Budgie,
    Cosmic,
    Hyprland,
    Sway,
    Other,
}

/// <summary>Session facts: desktop environment and display server.</summary>
public static class LinuxSession
{
    public static LinuxDesktop Desktop { get; } = Detect();

    public static bool IsWayland =>
        string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase)
        || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    public static bool IsX11 => !IsWayland && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));

    public static bool IsFlatpak => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FLATPAK_ID"));

    private static LinuxDesktop Detect()
    {
        var current = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? string.Empty).ToUpperInvariant();
        if (current.Contains("GNOME", StringComparison.Ordinal) || current.Contains("UBUNTU", StringComparison.Ordinal))
            return LinuxDesktop.Gnome;
        if (current.Contains("KDE", StringComparison.Ordinal))
            return LinuxDesktop.Kde;
        if (current.Contains("CINNAMON", StringComparison.Ordinal) || current.Contains("X-CINNAMON", StringComparison.Ordinal))
            return LinuxDesktop.Cinnamon;
        if (current.Contains("XFCE", StringComparison.Ordinal))
            return LinuxDesktop.Xfce;
        if (current.Contains("MATE", StringComparison.Ordinal))
            return LinuxDesktop.Mate;
        if (current.Contains("BUDGIE", StringComparison.Ordinal))
            return LinuxDesktop.Budgie;
        if (current.Contains("COSMIC", StringComparison.Ordinal))
            return LinuxDesktop.Cosmic;
        if (current.Contains("HYPRLAND", StringComparison.Ordinal))
            return LinuxDesktop.Hyprland;
        if (current.Contains("SWAY", StringComparison.Ordinal))
            return LinuxDesktop.Sway;
        return current.Length == 0 ? LinuxDesktop.Unknown : LinuxDesktop.Other;
    }
}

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
                        Bus.WriteOptions(ref w, ("transient", VariantValue.Bool(true)), ("urgency", VariantValue.Byte(0)), ("desktop-entry", VariantValue.String(AppPaths.AppId)));
                    else
                        Bus.WriteOptions(ref w, ("desktop-entry", VariantValue.String(AppPaths.AppId)));
                    w.WriteInt32(timeoutMs);
                }, m => m.GetBodyReader().ReadUInt32()).ConfigureAwait(false);
            if (transient)
                _lastTransientId = id;
        }
        catch (Exception ex)
        {
            Log.Warn("Notify", $"Notification failed: {ex.Message}");
        }
    }
}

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
            customOsd.Show(request);
        else
            notifications.NotifyTransient("MicMute", request.Text, icon);
    }

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) =>
        customOsd?.PickPositionAsync(current, darkTheme) ?? Task.FromResult<ScreenPosition?>(null);

    public void Dispose() => customOsd?.Dispose();
}

/// <summary>Dark mode from the XDG Settings portal (GNOME, KDE, Cinnamon, …), with live updates.</summary>
public sealed class PortalTheme : IThemeService, IDisposable
{
    private IDisposable? _subscription;

    public bool IsDark { get; private set; } = true;

    public bool IsSystemDark => IsDark;

    public event Action? Changed;

    public async Task StartAsync()
    {
        try
        {
            var value = await Bus.CallAsync("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "ReadOne", "ss",
                (ref MessageWriter w) =>
                {
                    w.WriteString("org.freedesktop.appearance");
                    w.WriteString("color-scheme");
                }, m => m.GetBodyReader().ReadVariantValue()).ConfigureAwait(false);
            IsDark = Unwrap(value) == 1;
            _subscription = await Bus.WatchSignalAsync("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "SettingChanged", m =>
            {
                var reader = m.GetBodyReader();
                if (reader.ReadString() != "org.freedesktop.appearance" || reader.ReadString() != "color-scheme")
                    return;
                IsDark = Unwrap(reader.ReadVariantValue()) == 1;
                Changed?.Invoke();
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Debug("Theme", $"Settings portal unavailable: {ex.Message}");
        }
    }

    private static uint Unwrap(VariantValue value) => value.Type == VariantValueType.Variant ? Unwrap(value.GetVariantValue()) : value.Type == VariantValueType.UInt32 ? value.GetUInt32() : 0;

    public void Dispose() => _subscription?.Dispose();
}

/// <summary>Physical idle time: Direct input events if active, else GNOME Mutter / org.freedesktop.ScreenSaver.</summary>
public sealed class LinuxIdle(Func<IIdleService?> evdev) : IIdleService
{
    public TimeSpan? GetIdleTime()
    {
        if (evdev() is { } direct && direct.GetIdleTime() is { } fromInput)
            return fromInput;
        try
        {
            if (LinuxSession.Desktop == LinuxDesktop.Gnome)
            {
                var ms = Bus.CallAsync("org.gnome.Mutter.IdleMonitor", "/org/gnome/Mutter/IdleMonitor/Core", "org.gnome.Mutter.IdleMonitor", "GetIdletime", null, null,
                    m => m.GetBodyReader().ReadUInt64()).GetAwaiter().GetResult();
                return TimeSpan.FromMilliseconds(ms);
            }
            var idle = Bus.CallAsync("org.freedesktop.ScreenSaver", "/org/freedesktop/ScreenSaver", "org.freedesktop.ScreenSaver", "GetSessionIdleTime", null, null,
                m => m.GetBodyReader().ReadUInt32()).GetAwaiter().GetResult();
            return LinuxSession.Desktop == LinuxDesktop.Kde ? TimeSpan.FromMilliseconds(idle) : TimeSpan.FromSeconds(idle);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>XDG Autostart (~/.config/autostart), honored by GNOME, KDE, Cinnamon, Xfce, MATE, Budgie.</summary>
public sealed class XdgAutostart : IAutostartService
{
    private static string FilePath => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c ? c : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart", AppPaths.AppId + ".desktop");

    public bool IsEnabled => File.Exists(FilePath) && !File.ReadAllText(FilePath).Contains("Hidden=true", StringComparison.Ordinal);

    public bool SupportsElevated => false;

    public bool IsElevated => false;

    public string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(FilePath))
                    File.Delete(FilePath);
                return null;
            }

            var exe = Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } appImage ? appImage : Environment.ProcessPath ?? "micmute";
            var exec = LinuxSession.IsFlatpak ? $"flatpak run {AppPaths.AppId} {arguments}" : $"\"{exe}\" {arguments}";
            var content = new StringBuilder()
                .AppendLine("[Desktop Entry]")
                .AppendLine("Type=Application")
                .AppendLine("Name=MicMute")
                .AppendLine("Comment=Microphone mute control")
                .AppendLine($"Exec={exec}")
                .AppendLine($"Icon={AppPaths.AppId}")
                .AppendLine("Terminal=false")
                .AppendLine("X-GNOME-Autostart-enabled=true")
                .AppendLine("X-GNOME-Autostart-Delay=3")
                .AppendLine("X-KDE-autostart-after=panel")
                .ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, content);
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}
