namespace MicMute.Core.Config;

/// <summary>What holding an <see cref="HotkeyMode.Auto"/> hotkey does to the microphone.</summary>
public enum HoldAction
{
    /// <summary>Live while held, muted otherwise (like push-to-talk).</summary>
    Unmute,

    /// <summary>Muted while held, live otherwise (like push-to-mute).</summary>
    Mute,
}