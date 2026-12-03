using MicMute.Core.Hotkeys;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

public sealed class OpenRgbConfig
{
    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 6742;
}