using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;

namespace MicMute.Core.Microphones;

/// <summary>Creates targets for selectors the core doesn't handle itself (e.g. Voicemeeter).</summary>
public interface IMicrophoneTargetProvider
{
    bool CanCreate(DeviceSelector selector);

    IMicrophoneTarget Create(DeviceSelector selector);

    /// <summary>Selectable entries for the microphone picker.</summary>
    IEnumerable<(DeviceSelector Selector, string DisplayName)> ListTargets();

    /// <summary>Extra targets to include in "All Microphones" (v1 issue #105).</summary>
    IEnumerable<IMicrophoneTarget> CreateAllTargets() => [];
}
