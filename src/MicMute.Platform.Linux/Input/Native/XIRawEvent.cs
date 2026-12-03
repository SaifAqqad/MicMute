using System.Runtime.InteropServices;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct XIRawEvent
{
    public int type;
    public nuint serial;
    public int send_event;
    public nint display;
    public int extension;
    public int evtype;
    public nuint time;
    public int deviceid;
    public int sourceid;
    public int detail;
    public int flags;
}
