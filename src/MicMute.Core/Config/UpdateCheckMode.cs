using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public enum UpdateCheckMode
{
    /// <summary>
    /// Not chosen yet (v1: AllowUpdateChecker = -1). Nothing asks, so it counts as <see cref="On"/>;
    /// kept so configs that stored it still load.
    /// </summary>
    Ask,
    Off,
    On,
}