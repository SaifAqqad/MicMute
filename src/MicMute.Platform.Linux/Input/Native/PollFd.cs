using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Input.Native;

[StructLayout(LayoutKind.Sequential)]
public struct PollFd
{
    public int fd;
    public short events;
    public short revents;
}
