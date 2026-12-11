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

    /// <summary>
    /// A word that isn't a command, such as a mistyped one. Starting the app (or opening the running
    /// one's settings) instead would hide the mistake from a script or keybinding.
    /// </summary>
    public string? UnknownCommand { get; set; }
}