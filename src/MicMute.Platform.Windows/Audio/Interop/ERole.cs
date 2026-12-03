using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

internal enum ERole
{
    eConsole = 0,
    eMultimedia = 1,
    eCommunications = 2,
}
