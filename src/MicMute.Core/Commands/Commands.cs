using System.Text.Json.Serialization;

namespace MicMute.Core.Commands;

/// <summary>A command sent by the CLI, IPC, DBus, the tray or a desktop keybinding.</summary>
public sealed class CommandRequest
{
    /// <summary>Command words, e.g. ["ptt", "press"] or ["profile", "Gaming"].</summary>
    public List<string> Words { get; set; } = [];

    /// <summary>Options without the leading dashes, e.g. "mic" → ["1", "default"], "json" → [].</summary>
    public Dictionary<string, List<string>> Options { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool Has(string option) => Options.ContainsKey(option);

    public string? Get(string option) => Options.TryGetValue(option, out var values) && values.Count > 0 ? values[^1] : null;

    public IReadOnlyList<string> GetAll(string option) => Options.TryGetValue(option, out var values) ? values : [];

    public string Verb => Words.Count > 0 ? Words[0].ToLowerInvariant() : string.Empty;

    public string? Word(int index) => index < Words.Count ? Words[index] : null;

    public override string ToString() =>
        string.Join(' ', Words.Concat(Options.SelectMany(o => o.Value.Count == 0 ? [$"--{o.Key}"] : o.Value.Select(v => $"--{o.Key} {v}"))));
}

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

/// <summary>Machine-readable state (`micmute status --json`). Versioned so scripts can rely on it.</summary>
public sealed class StatusSnapshot
{
    public int Version { get; set; } = 1;

    public string Profile { get; set; } = string.Empty;

    public string DefaultProfile { get; set; } = string.Empty;

    public List<string> Profiles { get; set; } = [];

    /// <summary>"muted" when every microphone is muted, "unmuted" when any is live, "unavailable" otherwise.</summary>
    public string State { get; set; } = "unavailable";

    public bool HotkeysPaused { get; set; }

    public string? HotkeyBackend { get; set; }

    public List<MicrophoneStatus> Microphones { get; set; } = [];
}

public sealed class MicrophoneStatus
{
    public int Index { get; set; }

    public string Name { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    /// <summary>"muted", "unmuted" or "unavailable".</summary>
    public string State { get; set; } = "unavailable";

    public string Mode { get; set; } = string.Empty;

    public string Device { get; set; } = string.Empty;
}

public sealed class DeviceInfo
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public bool? Muted { get; set; }

    public int? Volume { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = false, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CommandRequest))]
[JsonSerializable(typeof(CommandResponse))]
[JsonSerializable(typeof(StatusSnapshot))]
[JsonSerializable(typeof(List<DeviceInfo>))]
[JsonSerializable(typeof(List<string>))]
public sealed partial class CommandJsonContext : JsonSerializerContext;
