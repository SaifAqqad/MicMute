using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Native;

/// <summary>Raw Input, HID parsing and XInput declarations for <see cref="Input.WindowsGamepadService"/>.</summary>
internal static unsafe partial class GamepadNative
{
    public const uint WM_INPUT_DEVICE_CHANGE = 0x00FE;
    public const uint WM_INPUT = 0x00FF;
    public const uint WM_TIMER = 0x0113;
    public const uint RIDEV_REMOVE = 0x00000001;
    public const uint RIDEV_INPUTSINK = 0x00000100;
    public const uint RIDEV_DEVNOTIFY = 0x00002000;
    public const uint RID_INPUT = 0x10000003;
    public const uint RIDI_PREPARSEDDATA = 0x20000005;
    public const uint RIDI_DEVICENAME = 0x20000007;
    public const uint RIDI_DEVICEINFO = 0x2000000b;
    public const uint RIM_TYPEHID = 2;
    public const nint GIDC_ARRIVAL = 1;
    public const nint GIDC_REMOVAL = 2;
    public const int HIDP_STATUS_SUCCESS = 0x00110000;
    public const int HidP_Input = 0;
    public const uint ERROR_SUCCESS = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICE
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTHEADER
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nint WParam;
    }

    /// <summary>RID_DEVICE_INFO with the HID member of its union (the union is 24 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RID_DEVICE_INFO
    {
        public uint Size;
        public uint Type;
        public uint VendorId;
        public uint ProductId;
        public uint VersionNumber;
        public ushort UsagePage;
        public ushort Usage;
        public fixed byte Padding[8];
    }

    /// <summary>HIDP_VALUE_CAPS; only the logical range is read.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    public struct HIDP_VALUE_CAPS
    {
        [FieldOffset(40)]
        public int LogicalMin;

        [FieldOffset(44)]
        public int LogicalMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_GAMEPAD
    {
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_STATE
    {
        public uint PacketNumber;
        public XINPUT_GAMEPAD Gamepad;
    }

    /// <summary>XINPUT_CAPABILITIES_EX, filled by XInputGetCapabilitiesEx (xinput1_4 ordinal 108).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_CAPABILITIES_EX
    {
        public byte Type;
        public byte SubType;
        public ushort Flags;
        public XINPUT_GAMEPAD Gamepad;
        public ushort LeftMotorSpeed;
        public ushort RightMotorSpeed;
        public ushort VendorId;
        public ushort ProductId;
        public ushort ProductVersion;
        public ushort Unknown1;
        public uint Unknown2;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RegisterRawInputDevices(RAWINPUTDEVICE* devices, uint count, uint size);

    [LibraryImport("user32.dll")]
    public static partial uint GetRawInputData(nint rawInput, uint command, void* data, uint* size, uint headerSize);

    [LibraryImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")]
    public static partial uint GetRawInputDeviceInfo(nint device, uint command, void* data, uint* size);

    [LibraryImport("user32.dll")]
    public static partial nuint SetTimer(nint hwnd, nuint id, uint elapse, nint proc);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool KillTimer(nint hwnd, nuint id);

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetUsages(int reportType, ushort usagePage, ushort linkCollection, ushort* usages, uint* length, void* preparsed, byte* report, uint reportLength);

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetUsageValue(int reportType, ushort usagePage, ushort linkCollection, ushort usage, uint* value, void* preparsed, byte* report, uint reportLength);

    [LibraryImport("hid.dll")]
    public static partial int HidP_GetSpecificValueCaps(int reportType, ushort usagePage, ushort linkCollection, ushort usage, HIDP_VALUE_CAPS* caps, ushort* length, void* preparsed);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool HidD_GetProductString(nint file, char* buffer, uint length);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseHandle(nint handle);

    /// <summary>GetProcAddress by name or, with a value below 0x10000, by ordinal.</summary>
    [LibraryImport("kernel32.dll")]
    public static partial nint GetProcAddress(nint module, nint nameOrOrdinal);
}