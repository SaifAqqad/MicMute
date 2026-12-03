using Avalonia.Controls;
using MicMute.Core.Diagnostics;
using System.Runtime.InteropServices;

namespace MicMute.App.Services;

[StructLayout(LayoutKind.Sequential)]
internal struct XRectangle
{
    public short x;
    public short y;
    public ushort width;
    public ushort height;
}