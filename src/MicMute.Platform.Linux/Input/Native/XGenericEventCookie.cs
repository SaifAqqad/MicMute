using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct XGenericEventCookie
{
    public int type;
    public nuint serial;
    public int send_event;
    public nint display;
    public int extension;
    public int evtype;
    public uint cookie;
    public void* data;
}
