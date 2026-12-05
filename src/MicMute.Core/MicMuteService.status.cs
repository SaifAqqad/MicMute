using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Runtime;

namespace MicMute.Core;

/// <summary>Machine-readable status for the CLI, D-Bus and the settings window.</summary>
public sealed partial class MicMuteService
{
    public StatusSnapshot GetStatus()
    {
        var mics = _controllers.Select((c, i) => new MicrophoneStatus
        {
            Index = i + 1,
            Name = c.ShortName,
            FullName = c.FullName,
            State = StateName(c.State),
            Mode = c.Config.Mode.ToString(),
            Device = c.Config.Device.DisplayName,
        }).ToList();

        return new StatusSnapshot
        {
            Profile = ActiveProfile?.Name ?? string.Empty,
            DefaultProfile = Config.DefaultProfile,
            Profiles = Config.Profiles.Select(p => p.Name).ToList(),
            Microphones = mics,
            State = AggregateState(_controllers.Select(c => c.State).ToList()),
            HotkeysPaused = HotkeysPaused,
            HotkeyBackend = _platform.Input.Name,
        };
    }

    public static string StateName(MicState state) => state switch
    {
        MicState.Muted => "muted",
        MicState.Online => "unmuted",
        _ => "unavailable",
    };

    public static string AggregateState(IReadOnlyList<MicState> states)
    {
        if (states.Count == 0 || states.All(s => s == MicState.Unavailable))
        {
            return "unavailable";
        }

        return states.Any(s => s == MicState.Online) ? "unmuted" : "muted";
    }
}