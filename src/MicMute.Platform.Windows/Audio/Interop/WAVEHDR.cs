using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Audio.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct WAVEHDR
{
    public nint lpData;
    public uint dwBufferLength;
    public uint dwBytesRecorded;
    public nint dwUser;
    public uint dwFlags;
    public uint dwLoops;
    public nint lpNext;
    public nint reserved;
}