using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public enum UpdateCheckMode
{
    /// <summary>Ask once on first start (v1: AllowUpdateChecker = -1).</summary>
    Ask,
    Off,
    On,
}