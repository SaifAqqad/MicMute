using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public enum LinuxHotkeyBackend
{
    /// <summary>Pick automatically (X11 on X11; Direct input if readable, else Desktop shortcuts on Wayland).</summary>
    Auto,

    /// <summary>Read keyboards and mice directly from /dev/input (needs one-time access).</summary>
    Evdev,

    /// <summary>XDG GlobalShortcuts portal (the desktop binds and confirms the keys).</summary>
    Portal,

    /// <summary>X11 XInput2 / XGrabKey (X11 sessions only).</summary>
    X11,

    /// <summary>Don't listen for keys; only CLI/DBus commands.</summary>
    None,
}
