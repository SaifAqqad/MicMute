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
