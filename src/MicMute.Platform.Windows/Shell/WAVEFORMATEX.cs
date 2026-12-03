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

[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal struct WAVEFORMATEX
{
    public ushort wFormatTag;
    public ushort nChannels;
    public uint nSamplesPerSec;
    public uint nAvgBytesPerSec;
    public ushort nBlockAlign;
    public ushort wBitsPerSample;
    public ushort cbSize;
}
