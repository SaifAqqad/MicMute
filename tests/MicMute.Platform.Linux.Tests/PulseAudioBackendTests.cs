using MicMute.Platform.Linux.Audio;
using System.Diagnostics;

namespace MicMute.Platform.Linux.Tests;

/// <summary>
/// Integration tests against the running sound server. They create a temporary null source
/// ("micmute_test_source") so the user's real microphones are never touched.
/// Skipped where there's no PulseAudio/PipeWire server (e.g. CI containers).
/// </summary>
public sealed class PulseAudioBackendTests : IDisposable
{
    private const string TestSource = "micmute_test_source";
    private readonly string? _moduleId;

    public PulseAudioBackendTests()
    {
        if (!OperatingSystem.IsLinux() || Pactl("info") is null)
        {
            return;
        }

        _moduleId = LoadVirtualSource(TestSource, "MicMuteTestSource");
        Thread.Sleep(200);
    }

    public void Dispose()
    {
        if (!string.IsNullOrEmpty(_moduleId))
        {
            Pactl($"unload-module {_moduleId}");
        }
    }

    /// <summary>module-null-source on PulseAudio; a virtual-source null sink on PipeWire (which lacks module-null-source).</summary>
    private static string? LoadVirtualSource(string name, string description) =>
        Pactl($"load-module module-null-source source_name={name} source_properties=device.description={description}")?.Trim()
        ?? Pactl($"load-module module-null-sink sink_name={name} media.class=Audio/Source/Virtual sink_properties=device.description={description}")?.Trim();

    private static string? Pactl(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("pactl", args) { RedirectStandardOutput = true, RedirectStandardError = true });
            if (p is null)
            {
                return null;
            }

            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return p.ExitCode == 0 ? output : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool Wait(Func<bool> condition)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(20);
        }
        return false;
    }

    [Fact]
    public void ListsMutesAndSetsVolumeOnATestSource()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(_moduleId), "No sound server");
        using var backend = new PulseAudioBackend();

        var device = Assert.Single(backend.GetCaptureDevices(), d => d.Id == TestSource);
        Assert.Equal("MicMuteTestSource", device.Name);
        Assert.DoesNotContain(backend.GetCaptureDevices(), d => d.Id.EndsWith(".monitor", StringComparison.Ordinal));

        Assert.True(backend.TrySetMute(TestSource, true));
        Assert.True(backend.TryGetMute(TestSource, out var muted) && muted);
        Assert.Contains("Mute: yes", Pactl($"get-source-mute {TestSource}"));

        Assert.True(backend.TrySetVolume(TestSource, 42));
        Assert.True(backend.TryGetVolume(TestSource, out var volume));
        Assert.Equal(42, volume);

        Assert.True(backend.TrySetMute(TestSource, false));
        Assert.True(backend.TryGetMute(TestSource, out muted) && !muted);
    }

    [Fact]
    public void ReportsExternalChanges()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(_moduleId), "No sound server");
        using var backend = new PulseAudioBackend();
        bool? lastMuted = null;
        backend.DeviceChanged += (_, e) =>
        {
            if (e.DeviceId == TestSource)
            {
                lastMuted = e.Muted;
            }
        };

        Pactl($"set-source-mute {TestSource} 1");
        Assert.True(Wait(() => lastMuted == true));
        Pactl($"set-source-mute {TestSource} 0");
        Assert.True(Wait(() => lastMuted == false));
    }

    [Fact]
    public void ReportsDeviceListChanges()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(_moduleId), "No sound server");
        using var backend = new PulseAudioBackend();
        var changes = 0;
        backend.DevicesChanged += (_, _) => Interlocked.Increment(ref changes);

        var module = LoadVirtualSource("micmute_test_source2", "MicMuteTestSource2");
        try
        {
            Assert.True(Wait(() => changes > 0));
            Assert.Contains(backend.GetCaptureDevices(), d => d.Id == "micmute_test_source2");
        }
        finally
        {
            Pactl($"unload-module {module}");
        }
    }

    [Fact]
    public void MetersLevels()
    {
        Assert.SkipWhen(string.IsNullOrEmpty(_moduleId), "No sound server");
        using var backend = new PulseAudioBackend();
        var readings = 0;
        using var meter = backend.CreateLevelMeter(TestSource);
        Assert.NotNull(meter);
        meter.LevelChanged += _ => Interlocked.Increment(ref readings);

        Assert.True(Wait(() => readings > 2));
    }
}