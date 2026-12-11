namespace MicMute.Core.Config;

/// <summary>What counts as being away for the idle mute.</summary>
public enum AfkTrigger
{
    /// <summary>No keyboard or mouse input.</summary>
    NoInput,

    /// <summary>Nothing heard on the microphone.</summary>
    Silence,

    /// <summary>Neither input nor sound: talking or typing both count as being there.</summary>
    NoInputAndSilence,
}