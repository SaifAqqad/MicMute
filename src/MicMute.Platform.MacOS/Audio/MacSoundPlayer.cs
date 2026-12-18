using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Audio;

/// <summary>Feedback sounds via NSSound on a chosen output device (by CoreAudio UID).</summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacSoundPlayer(Func<string?, string?> resolveDeviceUid) : ISoundPlayer
{
    private readonly Dictionary<string, byte[]> _cache = [];
    private nint _current;

    public void Prepare(string? device, int volume)
    {
        foreach (var kind in Enum.GetValues<SoundKind>())
        {
            _cache[kind.ToString()] = BuiltInResources.ReadSound(kind);
        }
    }

    public void Play(SoundKind kind, string? customFile, string? device, int volume)
    {
        var key = customFile ?? kind.ToString();
        if (!_cache.TryGetValue(key, out var bytes))
        {
            _cache[key] = bytes = customFile is not null ? File.ReadAllBytes(customFile) : BuiltInResources.ReadSound(kind);
        }

        var uid = resolveDeviceUid(device);
        OnMainThread(() =>
        {
            if (_current != 0)
            {
                Send(_current, Sel("stop"));
                Send(_current, Sel("release"));
            }
            fixed (byte* p = bytes)
            {
                var data = Send(Class("NSData"), Sel("dataWithBytes:length:"), (nint)p, bytes.Length);
                _current = Send(Send(Class("NSSound"), Sel("alloc")), Sel("initWithData:"), data);
            }
            if (_current == 0)
            {
                return;
            }

            if (uid is not null)
            {
                Send(_current, Sel("setPlaybackDeviceIdentifier:"), NSString(uid));
            }

            Send(_current, Sel("setVolume:"), Math.Clamp(volume, 0, 100) / 100f);
            Send(_current, Sel("play"));
        });
    }

    public void Dispose()
    {
    }
}