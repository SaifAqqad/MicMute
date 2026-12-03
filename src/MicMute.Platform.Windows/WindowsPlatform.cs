using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Platform.Windows.Audio;
using MicMute.Platform.Windows.Input;
using MicMute.Platform.Windows.Shell;

namespace MicMute.Platform.Windows;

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
            Tray = tray,
            Osd = osd,
            Overlay = overlay,
            Windows = new WindowsWindowTracker(),
            Idle = input,
            Sound = new WaveOutSoundPlayer(),
            Notifications = tray,
            Autostart = new WindowsAutostart(),
            Theme = theme,
        };
    }

    /// <summary>Migration hooks: layout-aware VK mapping and v1 display IDs.</summary>
    public static LegacyImportOptions LegacyImportOptions(string assetDestination) => new()
    {
        VirtualKeyMapper = MapVirtualKey,
        DisplayIdMapper = legacy => Displays().FirstOrDefault(d => string.Equals(d.LegacyId, legacy, StringComparison.OrdinalIgnoreCase)).Id,
        AssetDestinationDirectory = assetDestination,
    };

    /// <summary>VK → physical key with the user's current keyboard layout (AZERTY etc.).</summary>
    public static Key MapVirtualKey(int vk)
    {
        var layout = GetKeyboardLayout(0);
        var scan = MapVirtualKeyExW((uint)vk, 4 /* MAPVK_VK_TO_VSC_EX */, layout);
        if (scan == 0)
            return Key.Unknown;
        var extended = (scan & 0xFF00) is 0xE000 or 0xE100;
        return KeyMaps.FromScanCode((int)(scan & 0xFF) | (extended ? 0x100 : 0));
    }

    public readonly record struct DisplayInfo(string DeviceName, string Id, string LegacyId);

    /// <summary>
    /// Connected monitors with a stable EDID-based ID ("edid:MFG-PRODUCT-SERIAL") and v1's ID
    /// ("&lt;DeviceString&gt;_&lt;serial&gt;") so v1 overlay positions can be mapped.
    /// </summary>
    public static List<DisplayInfo> Displays()
    {
        var result = new List<DisplayInfo>();
        var adapter = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
        for (uint a = 0; EnumDisplayDevicesW(null, a, ref adapter, 0); a++)
        {
            var adapterName = new string(adapter.DeviceName);
            var monitor = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            for (uint m = 0; EnumDisplayDevicesW(adapterName, m, ref monitor, 1 /* EDD_GET_DEVICE_INTERFACE_NAME */); m++)
            {
                var deviceString = new string(monitor.DeviceString).Trim();
                var interfaceName = new string(monitor.DeviceID); // \\?\DISPLAY#DEL41B0#5&...#{guid}
                var parts = interfaceName.Split('#');
                if (parts.Length < 3)
                    continue;
                var edid = ReadEdid(parts[1], parts[2]);
                var (id, serial) = ParseEdid(edid, parts[1]);
                result.Add(new DisplayInfo(adapterName, id, $"{deviceString}_{serial}"));
            }
        }
        return result;
    }

    private static byte[]? ReadEdid(string model, string instance)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{model}\{instance}\Device Parameters");
        return key?.GetValue("EDID") as byte[];
    }

    private static (string Id, string Serial) ParseEdid(byte[]? edid, string model)
    {
        if (edid is null || edid.Length < 128)
            return ($"edid:{model}", string.Empty);
        var mfg = (edid[8] << 8) | edid[9];
        var vendor = new string([(char)('A' - 1 + ((mfg >> 10) & 0x1F)), (char)('A' - 1 + ((mfg >> 5) & 0x1F)), (char)('A' - 1 + (mfg & 0x1F))]);
        var product = (edid[11] << 8) | edid[10];
        var serial = string.Empty;
        for (var offset = 54; offset <= 108; offset += 18)
        {
            if (edid[offset] == 0 && edid[offset + 1] == 0 && edid[offset + 3] == 0xFF)
                serial = Encoding.ASCII.GetString(edid, offset + 5, 13).Split('\n')[0].Trim();
        }
        if (serial.Length == 0)
            serial = BitConverter.ToUInt32(edid, 12).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return ($"edid:{vendor}-{product:X4}-{serial}", serial);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICEW
    {
        public uint cb;
        public fixed char DeviceName[32];
        public fixed char DeviceString[128];
        public uint StateFlags;
        public fixed char DeviceID[128];
        public fixed char DeviceKey[128];
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayDevicesW(string? device, uint index, ref DISPLAY_DEVICEW info, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint GetKeyboardLayout(uint thread);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, nint layout);
}
