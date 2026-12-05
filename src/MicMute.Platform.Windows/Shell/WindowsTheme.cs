using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>Light/dark from the registry (apps theme for UI/OSD, system theme for the taskbar icon).</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsTheme : IThemeService, IDisposable
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly Timer _timer;

    public WindowsTheme()
    {
        Read();
        _timer = new Timer(_ =>
        {
            var (dark, systemDark) = (IsDark, IsSystemDark);
            Read();
            if (dark != IsDark || systemDark != IsSystemDark)
            {
                Changed?.Invoke();
            }
        }, null, 2000, 2000);
    }

    public bool IsDark { get; private set; }

    public bool IsSystemDark { get; private set; }

    public event Action? Changed;

    private void Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        IsDark = key?.GetValue("AppsUseLightTheme") is int apps ? apps == 0 : false;
        IsSystemDark = key?.GetValue("SystemUsesLightTheme") is int system ? system == 0 : true;
    }

    public void Dispose() => _timer.Dispose();
}