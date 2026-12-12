using System.Runtime.InteropServices;

namespace MicMute.Platform.MacOS.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct CGRect
{
    public double X;
    public double Y;
    public double Width;
    public double Height;

    public readonly bool Contains(CGRect other) =>
        other.X >= X && other.Y >= Y && other.X + other.Width <= X + Width && other.Y + other.Height <= Y + Height;
}