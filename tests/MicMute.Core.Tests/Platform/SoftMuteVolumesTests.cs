using MicMute.Core.Platform.Audio;

namespace MicMute.Core.Tests.Platform;

public class SoftMuteVolumesTests
{
    private readonly Dictionary<string, int> _saved = [];
    private int _saves;

    private SoftMuteVolumes Create() => new(_saved, () => _saves++);

    [Fact]
    public void UnmuteRestoresTheVolumeFromBeforeTheMute()
    {
        var volumes = Create();
        volumes.Mute("mic", 60);

        Assert.True(volumes.IsMuted("mic"));
        Assert.Equal(60, volumes.Unmute("mic", 0));
        Assert.False(volumes.IsMuted("mic"));
    }

    [Fact]
    public void UnmutingALiveMicrophoneLeavesItsVolumeAlone()
    {
        Assert.Null(Create().Unmute("mic", 60));
    }

    [Fact]
    public void AQuickUnmuteStillRestoresWhileTheDeviceReportsItsOldVolume()
    {
        var volumes = Create();
        volumes.Mute("mic", 60);

        Assert.Equal(60, volumes.Unmute("mic", 60));
    }

    [Fact]
    public void MutingAgainBeforeTheVolumeIsBackKeepsTheRealVolume()
    {
        var volumes = Create();
        volumes.Mute("mic", 60);
        volumes.Unmute("mic", 0);
        volumes.Mute("mic", 0);

        Assert.Equal(60, volumes.Unmute("mic", 0));
    }

    [Fact]
    public void TheVolumeSurvivesACrashWhileMuted()
    {
        Create().Mute("mic", 60);

        Assert.Equal(60, Create().Unmute("mic", 0));
    }

    [Fact]
    public void AMicrophoneThatWasAlwaysAtZeroGetsFullVolume()
    {
        Assert.Equal(100, Create().Unmute("mic", 0));
    }

    [Fact]
    public void ANewVolumeWaitsForTheUnmute()
    {
        var volumes = Create();
        volumes.Mute("mic", 60);

        Assert.True(volumes.TryDefer("mic", 40, 0));
        Assert.Equal(40, volumes.Unmute("mic", 0));
    }

    [Fact]
    public void ANewVolumeAppliesNowWhenAnotherAppTurnedTheMicrophoneUp()
    {
        var volumes = Create();
        volumes.Mute("mic", 60);

        Assert.False(volumes.TryDefer("mic", 40, 80));
    }

    [Fact]
    public void RepeatedMutesAtTheSameVolumeSaveOnce()
    {
        var volumes = Create();
        for (var i = 0; i < 3; i++)
        {
            volumes.Mute("mic", 60);
            volumes.Unmute("mic", 0);
        }

        Assert.Equal(1, _saves);
    }
}