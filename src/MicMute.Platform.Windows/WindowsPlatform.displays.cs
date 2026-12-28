using MicMute.Core.Platform.Shell;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows;

/// <summary>Connected monitors and the IDs that tell them apart.</summary>
public static unsafe partial class WindowsPlatform
{
    private const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;
    private const uint DISPLAY_DEVICE_ACTIVE = 1;

    /// <summary>
    /// Active monitors, identified by their EDID (model and serial) plus the port, since displays of the
    /// same model can lack a serial or share one.
    /// </summary>
    public static List<DisplayInfo> Displays()
    {
        var result = new List<DisplayInfo>();
        var adapter = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
        for (uint a = 0; EnumDisplayDevicesW(null, a, ref adapter, 0); a++)
        {
            var adapterName = new string(adapter.DeviceName);
            var monitor = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            for (uint m = 0; EnumDisplayDevicesW(adapterName, m, ref monitor, EDD_GET_DEVICE_INTERFACE_NAME); m++)
            {
                var parts = new string(monitor.DeviceID).Split('#'); // \\?\DISPLAY#DEL41B0#5&...&UID4353#{guid}
                if (parts.Length < 3 || (monitor.StateFlags & DISPLAY_DEVICE_ACTIVE) == 0)
                {
                    continue;
                }

                var name = new string(monitor.DeviceString).Trim();
                result.Add(new DisplayInfo(adapterName, Identify(name, parts[1], parts[2])));
            }
        }

        return result;
    }

    /// <summary>The GDI device name (<c>\\.\DISPLAY1</c>) of a monitor handle; null if it's gone.</summary>
    public static string? DisplayDeviceName(nint monitor)
    {
        var info = new MONITORINFOEXW { cbSize = (uint)sizeof(MONITORINFOEXW) };
        return GetMonitorInfoW(monitor, ref info) ? new string(info.szDevice) : null;
    }

    private static DisplayIdentity Identify(string name, string model, string instance)
    {
        // The whole instance ("5&1b0e5cb1&0&UID4353"): the UID alone only numbers the ports of one graphics adapter.
        var edid = MonitorEdid.Parse(ReadEdid(model, instance));
        var id = edid is null ? model : edid.Serial is null ? edid.Model : $"{edid.Model}-{edid.Serial}";
        return new DisplayIdentity($"edid:{id}{DisplayIdentity.PortSeparator}{instance}", name, $"{name}_{edid?.RawSerial}");
    }

    private static byte[]? ReadEdid(string model, string instance)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{model}\{instance}\Device Parameters");
        return key?.GetValue("EDID") as byte[];
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayDevicesW(string? device, uint index, ref DISPLAY_DEVICEW info, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint monitor, ref MONITORINFOEXW info);
}