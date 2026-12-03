using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

internal enum EDataFlow
{
    eRender = 0,
    eCapture = 1,
    eAll = 2,
}
