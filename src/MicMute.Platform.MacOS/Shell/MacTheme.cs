using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>Dark mode from NSUserDefaults (AppleInterfaceStyle), polled for changes.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacTheme : IThemeService, IDisposable
{
    private readonly Timer _timer;

    public MacTheme()
    {
        IsDark = Read();
        _timer = new Timer(_ =>
        {
            var dark = Read();
            if (dark == IsDark)
            {
                return;
            }

            IsDark = dark;
            Changed?.Invoke();
        }, null, 2000, 2000);
    }

    public bool IsDark { get; private set; }

    public bool IsSystemDark => IsDark;

    public event Action? Changed;

    private static bool Read()
    {
        using var pool = new AutoreleasePool();
        var defaults = Send(Class("NSUserDefaults"), Sel("standardUserDefaults"));
        return FromNSString(Send(defaults, Sel("stringForKey:"), NSString("AppleInterfaceStyle"))) == "Dark";
    }

    public void Dispose() => _timer.Dispose();
}