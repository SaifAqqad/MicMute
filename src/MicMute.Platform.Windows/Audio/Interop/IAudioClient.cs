using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MicMute.Platform.Windows.Audio.Interop;

// WASAPI stream interfaces. Method order must match the vtables.

[GeneratedComInterface]
[Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")]
internal partial interface IAudioClient
{
    /// <summary><paramref name="format"/> points at a WAVEFORMATEX, which may be followed by its extension.</summary>
    [PreserveSig] int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, nint format, nint sessionGuid);

    [PreserveSig] int GetBufferSize(out uint frames);

    [PreserveSig] int GetStreamLatency(out long latency);

    [PreserveSig] int GetCurrentPadding(out uint frames);

    [PreserveSig] int IsFormatSupported(int shareMode, nint format, out nint closestMatch);

    /// <summary>The engine's own format, allocated with CoTaskMemAlloc.</summary>
    [PreserveSig] int GetMixFormat(out nint format);

    [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);

    [PreserveSig] int Start();

    [PreserveSig] int Stop();

    [PreserveSig] int Reset();

    [PreserveSig] int SetEventHandle(nint handle);

    [PreserveSig] int GetService(in Guid iid, out nint service);
}