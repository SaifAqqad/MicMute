using MicMute.Core.Platform.Input;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Input;

/// <summary>A controller the HID manager matched.</summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe class MacPad(nint device, GamepadState state, bool dualSense) : IDisposable
{
    public nint Device { get; } = device;

    public GamepadState State { get; } = state;

    public bool DualSense { get; } = dualSense;

    /// <summary>Where IOKit writes raw reports (PlayStation controllers only).</summary>
    public byte* ReportBuffer { get; set; }

    public void Dispose()
    {
        if (ReportBuffer is not null)
        {
            NativeMemory.Free(ReportBuffer);
            ReportBuffer = null;
        }
    }
}