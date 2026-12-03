using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

public sealed class CommandResponse
{
    /// <summary>0 = success. "status" uses 0 = unmuted, 1 = muted, 2 = unavailable; 3 = not running; 64+ = usage errors.</summary>
    public int ExitCode { get; set; }

    public string? Output { get; set; }

    public string? Error { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StatusSnapshot? Status { get; set; }

    public static CommandResponse Ok(string? output = null) => new() { Output = output };

    public static CommandResponse Fail(string error, int code = 1) => new() { ExitCode = code, Error = error };
}
