using System.Text.Json.Serialization;

namespace MicMute.Core.Config;

/// <summary>Sets ASUS Aura Sync devices to a color (falls back to OpenRGB where the Aura SDK isn't available).</summary>
public sealed class AuraSyncActionConfig : ActionConfig
{
    public const string TypeName = "AuraSync";

    protected override string TypeNameCore => TypeName;

    public string MuteColor { get; set; } = "#FF572D";

    public string UnmuteColor { get; set; } = "#FF572D";
}
