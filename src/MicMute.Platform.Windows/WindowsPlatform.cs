using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Feedback;
using MicMute.Platform.Windows.Audio;
using MicMute.Platform.Windows.Input;
using MicMute.Platform.Windows.Shell;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows;

/// <summary>Builds the Windows platform services and the hooks for importing 1.x settings.</summary>
[SupportedOSPlatform("windows")]
public static unsafe partial class WindowsPlatform
{
    public static PlatformServices Create(IOsdService? osd, IOverlayService? overlay)
    {
        var theme = new WindowsTheme();
        var tray = new Win32Tray(() => theme.IsSystemDark);
        theme.Changed += tray.RefreshTheme;
        var input = new LowLevelHookBackend();
        return new PlatformServices
        {
            Name = "Windows",
            Audio = new CoreAudioBackend(),
            Input = input,
            Gamepads = new WindowsGamepadService(),
            Tray = tray,
            Osd = osd,
            Overlay = overlay,
            Windows = new WindowsWindowTracker(),
            Idle = input,
            Sound = new WasapiSoundPlayer(),
            Notifications = tray,
            Autostart = WindowsPackage.IsPackaged ? new PackagedAutostart() : new WindowsAutostart(),
            Theme = theme,
        };
    }

    /// <summary>Migration hooks: layout-aware VK mapping and v1 display IDs.</summary>
    public static LegacyImportOptions LegacyImportOptions(string assetDestination) => new()
    {
        VirtualKeyMapper = MapVirtualKey,
        DisplayIdMapper = legacy => Displays().Find(d => string.Equals(d.Identity.LegacyId, legacy, StringComparison.OrdinalIgnoreCase))?.Identity.Id,
        AssetDestinationDirectory = assetDestination,
    };

    /// <summary>VK → physical key with the user's current keyboard layout (AZERTY etc.).</summary>
    public static Key MapVirtualKey(int vk)
    {
        var layout = GetKeyboardLayout(0);
        var scan = MapVirtualKeyExW((uint)vk, 4 /* MAPVK_VK_TO_VSC_EX */, layout);
        if (scan == 0)
        {
            return Key.Unknown;
        }

        var extended = (scan & 0xFF00) is 0xE000 or 0xE100;
        return KeyMaps.FromScanCode((int)(scan & 0xFF) | (extended ? 0x100 : 0));
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetKeyboardLayout(uint thread);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, nint layout);
}