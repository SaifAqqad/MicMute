using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

[StructLayout(LayoutKind.Sequential)]
internal struct PropVariant
{
    public ushort vt;
    public ushort reserved1;
    public ushort reserved2;
    public ushort reserved3;
    public nint value;
    public nint value2;

    public const ushort VT_LPWSTR = 31;
    public const ushort VT_CLSID = 72;
}