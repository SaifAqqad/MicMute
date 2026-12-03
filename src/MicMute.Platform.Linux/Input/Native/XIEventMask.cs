using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct XIEventMask
{
    public int deviceid;
    public int mask_len;
    public byte* mask;
}
