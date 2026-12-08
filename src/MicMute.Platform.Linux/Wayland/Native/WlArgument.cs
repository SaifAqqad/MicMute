using System.Runtime.InteropServices;

namespace MicMute.Platform.Linux.Wayland.Native;

/// <summary><c>union wl_argument</c>: one request or event argument, read by the type in the message signature.</summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
internal struct WlArgument
{
    [FieldOffset(0)] public int I;
    [FieldOffset(0)] public uint U;
    /// <summary>wl_fixed_t: 24.8 signed fixed point.</summary>
    [FieldOffset(0)] public int F;
    [FieldOffset(0)] public nint S;
    [FieldOffset(0)] public nint O;
    [FieldOffset(0)] public uint N;
    [FieldOffset(0)] public int H;

    public readonly double Fixed => F / 256.0;

    public static WlArgument Int(int value) => new() { I = value };

    public static WlArgument Uint(uint value) => new() { U = value };

    public static WlArgument Object(nint value) => new() { O = value };

    public static WlArgument NewId => default;
}