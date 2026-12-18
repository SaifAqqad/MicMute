using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Audio;

public interface ISoundPlayer : IDisposable
{
    /// <summary>Plays a built-in sound or a custom file on the device whose name contains <paramref name="device"/>.</summary>
    void Play(SoundKind kind, string? customFile, string? device, int volume);

    /// <summary>
    /// Gets ready to play at <paramref name="volume"/> so the first real sound starts quickly and doesn't pop
    /// (v1 "warm-up").
    /// </summary>
    void Prepare(string? device, int volume);
}