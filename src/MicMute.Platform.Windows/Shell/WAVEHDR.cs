using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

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
