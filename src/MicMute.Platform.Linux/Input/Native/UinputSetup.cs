using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
public unsafe struct UinputSetup
{
    public ushort bustype;
    public ushort vendor;
    public ushort product;
    public ushort version;
    public fixed byte name[80];
    public uint ff_effects_max;
}
