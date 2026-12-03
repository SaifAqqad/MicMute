using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Native;

public delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);
