using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

[Flags]
internal enum EvdevDeviceKind
{
    None = 0,
    Keyboard = 1,
    Mouse = 2,
}
