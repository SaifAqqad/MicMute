using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public enum DeviceKind
{
    /// <summary>The system default capture device (re-resolved on every use).</summary>
    Default,

    /// <summary>Every capture device.</summary>
    All,

    /// <summary>A specific device by name/ID.</summary>
    Named,

    /// <summary>A Voicemeeter strip or bus (Windows).</summary>
    Voicemeeter,
}
