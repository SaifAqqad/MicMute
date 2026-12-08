namespace MicMute.Core.Platform.Feedback;

/// <summary>Broad device groups, enough to pick an icon.</summary>
public enum LightingDeviceKind
{
    Other,
    Keyboard,
    Mouse,
    Headset,
    Speaker,
    Microphone,
    Monitor,

    /// <summary>Inside the PC: motherboard, memory, graphics card, cooler, storage, case.</summary>
    Component,

    /// <summary>LED strips, lamps and other plain lights.</summary>
    Light,
}