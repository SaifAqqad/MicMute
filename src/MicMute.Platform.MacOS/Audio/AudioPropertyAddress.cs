using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.MacOS.Native;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Audio;

[StructLayout(LayoutKind.Sequential)]
internal struct AudioPropertyAddress
{
    public uint Selector;
    public uint Scope;
    public uint Element;
}