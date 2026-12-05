using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.DBus;
using System.Text;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Shell;

/// <summary>Physical idle time: Direct input events if active, else GNOME Mutter / org.freedesktop.ScreenSaver.</summary>
public sealed class LinuxIdle(Func<IIdleService?> evdev) : IIdleService
{
    public TimeSpan? GetIdleTime()
    {
        if (evdev() is { } direct && direct.GetIdleTime() is { } fromInput)
        {
            return fromInput;
        }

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