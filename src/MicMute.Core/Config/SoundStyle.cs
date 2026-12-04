namespace MicMute.Core.Config;

/// <summary>Which pair of sounds a profile plays when the microphone changes.</summary>
public enum SoundStyle
{
    /// <summary>Push-to-talk and push-to-mute play the push-to-talk sounds; other hotkeys the mute and unmute sounds.</summary>
    MatchHotkey,

    /// <summary>Always the mute and unmute sounds.</summary>
    MuteUnmute,

    /// <summary>Always the push-to-talk sounds.</summary>
    PushToTalk,
}