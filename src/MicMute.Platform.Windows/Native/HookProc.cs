using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

public delegate nint HookProc(int code, nint wParam, nint lParam);
