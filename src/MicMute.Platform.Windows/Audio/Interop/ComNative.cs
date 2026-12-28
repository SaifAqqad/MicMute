using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Audio.Interop;

// Core Audio (MMDevice API / WASAPI endpoint) interfaces. Method order must match the vtables.

[SupportedOSPlatform("windows")]
internal static partial class ComNative
{
    public static readonly Guid CLSID_MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    public static readonly Guid IID_IMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    public static readonly Guid IID_IAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    public static readonly Guid IID_IAudioMeterInformation = new("C02216F6-8C67-4B5B-9D00-D008E73E0064");
    public static readonly Guid IID_IAudioClient = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
    public static readonly Guid IID_IAudioCaptureClient = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
    public static readonly Guid IID_IAudioRenderClient = new("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
    public const uint CLSCTX_ALL = 0x17;
    public const uint DEVICE_STATE_ACTIVE = 0x1;
    public const int AUDCLNT_SHAREMODE_SHARED = 0;
    public const uint AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM = 0x80000000;
    public const uint AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY = 0x08000000;
    public const uint AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000;
    public const int AUDCLNT_E_UNSUPPORTED_FORMAT = unchecked((int)0x88890008);
    public const ushort WAVE_FORMAT_PCM = 1;
    public const ushort WAVE_FORMAT_IEEE_FLOAT = 3;
    public const ushort WAVE_FORMAT_EXTENSIBLE = 0xFFFE;

    /// <summary>Where WAVEFORMATEXTENSIBLE keeps its sub-format, whose first two bytes are a plain format tag.</summary>
    public const int SubFormatOffset = 24;

    public static readonly StrategyBasedComWrappers Wrappers = new();

    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [LibraryImport("ole32.dll")]
    public static partial int PropVariantClear(ref PropVariant value);

    [LibraryImport("ole32.dll")]
    public static partial void CoTaskMemFree(nint pointer);

    public static T Wrap<T>(nint pointer) => Wrap<T>(pointer, CreateObjectFlags.None);

    /// <summary>
    /// A wrapper of its own rather than the shared cached one, for objects released early with
    /// <see cref="ComObject.FinalRelease"/>: releasing a shared one would break its other users.
    /// </summary>
    public static T WrapUnique<T>(nint pointer) => Wrap<T>(pointer, CreateObjectFlags.UniqueInstance);

    private static T Wrap<T>(nint pointer, CreateObjectFlags flags)
    {
        try
        {
            return (T)Wrappers.GetOrCreateObjectForComInstance(pointer, flags);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }
}