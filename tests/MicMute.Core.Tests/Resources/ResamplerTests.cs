using MicMute.Core.Resources;

namespace MicMute.Core.Tests.Resources;

public class ResamplerTests
{
    [Theory]
    [InlineData(48000, 44100)]
    [InlineData(44100, 48000)]
    [InlineData(48000, 192000)]
    [InlineData(48000, 16000)]
    public void KeepsATonePure(int from, int to)
    {
        var result = Resampler.Convert(Tone(1000, from), 2, from, to);
        var expected = Tone(1000, to);
        Assert.Equal(expected.Length, result.Length);

        // The ends ring where the tone is cut off, so compare the middle.
        var worst = Enumerable.Range(expected.Length / 4, expected.Length / 2).Max(i => Math.Abs(expected[i] - result[i]));
        Assert.True(worst < 0.0005, $"off by {worst}");
    }

    [Fact]
    public void RemovesWhatTheLowerRateCannotHold()
    {
        var result = Resampler.Convert(Tone(12000, 48000), 2, 48000, 16000);
        Assert.True(result.Skip(result.Length / 4).Take(result.Length / 2).Max(Math.Abs) < 0.0005);
    }

    [Fact]
    public void ReadsWavFilesAsStereo()
    {
        var wav = WavFile.Parse(BuiltInResources.ReadSound(MicMute.Core.Platform.Audio.SoundKind.Mute));
        var stereo = wav.ToStereo();
        var pcm = wav.ToPcm16();
        Assert.Equal(pcm.Length * 2, stereo.Length);
        Assert.Equal(pcm[1000] / 32768f, stereo[2000]);
        Assert.Equal(stereo[2000], stereo[2001]);
    }

    private static float[] Tone(double frequency, int rate) =>
        [.. Enumerable.Range(0, rate / 5 * 2).Select(i => (float)Math.Sin(2 * Math.PI * frequency * (i / 2) / rate))];
}