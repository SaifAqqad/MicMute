using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeSound : ISoundPlayer
{
    public List<SoundKind> Played { get; } = [];

    public void Play(SoundKind kind, string? customFile, string? device, int volume) => Played.Add(kind);

    public void Prepare(string? device, int volume)
    {
    }

    public void Dispose()
    {
    }
}