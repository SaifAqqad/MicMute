using System.Runtime.InteropServices;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyKey
{
    public Guid fmtid;
    public uint pid;

    /// <summary>PKEY_Device_FriendlyName: "Headset Microphone (Razer Barracuda X)".</summary>
    public static PropertyKey FriendlyName => new() { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };

    /// <summary>PKEY_Device_ContainerId: the physical device behind the endpoint.</summary>
    public static PropertyKey ContainerId => new() { fmtid = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), pid = 2 };
}