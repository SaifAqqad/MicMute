using System.Text.Json;
using System.Text.Json.Serialization;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Config;

public sealed class OpenRgbConfig
{
    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 6742;
}
