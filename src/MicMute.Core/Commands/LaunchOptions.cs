namespace MicMute.Core.Commands;

/// <summary>Options that start the app (as opposed to commands sent to a running instance).</summary>
public sealed class LaunchOptions
{
    public string? Profile { get; set; }

    public bool Debug { get; set; }

    public string? LogFile { get; set; }

    public string? ConfigPath { get; set; }

    public bool Background { get; set; }

    /// <summary>A command to run against the (possibly newly started) instance.</summary>
    public CommandRequest? Command { get; set; }

    public bool NoStart { get; set; }

    public bool ShowHelp { get; set; }

    public bool ShowVersion { get; set; }

    public List<string> Ignored { get; } = [];
}
