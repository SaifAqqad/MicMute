using MicMute.Core;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Microphones;
using MicMute.Core.Platform;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Integrations.Voicemeeter;

/// <summary>Voicemeeter strips and buses as MicMute microphones (selectors "Strip[0]" / "Bus[1]").</summary>
[SupportedOSPlatform("windows")]
public sealed class VoicemeeterTargetProvider(VoicemeeterRemote remote) : IMicrophoneTargetProvider
{
    public bool CanCreate(DeviceSelector selector) => selector.Kind == DeviceKind.Voicemeeter;

    public IMicrophoneTarget Create(DeviceSelector selector) => new VoicemeeterTarget(remote, selector.Name ?? "Strip[0]", selector.Property);

    public IEnumerable<(DeviceSelector Selector, string DisplayName)> ListTargets()
    {
        var (strips, buses, physical) = remote.Layout;
        for (var i = 0; i < strips; i++)
        {
            yield return (new DeviceSelector { Kind = DeviceKind.Voicemeeter, Name = $"Strip[{i}]" }, $"Voicemeeter - {Label($"Strip[{i}]")}");
        }
        // v1 listed only virtual buses.
        for (var i = physical; i < buses; i++)
        {
            yield return (new DeviceSelector { Kind = DeviceKind.Voicemeeter, Name = $"Bus[{i}]" }, $"Voicemeeter - {Label($"Bus[{i}]")}");
        }
    }

    public IEnumerable<IMicrophoneTarget> CreateAllTargets()
    {
        var (strips, _, _) = remote.Layout;
        for (var i = 0; i < strips; i++)
        {
            yield return new VoicemeeterTarget(remote, $"Strip[{i}]", null);
        }
    }

    private string Label(string name) => remote.GetString($"{name}.Label") is { Length: > 0 } label ? label : name;
}