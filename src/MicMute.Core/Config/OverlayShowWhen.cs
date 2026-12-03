using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public enum OverlayShowWhen
{
    Unmuted,
    Muted,
    Always,
}