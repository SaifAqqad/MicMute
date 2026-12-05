using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Audio;
using System.Text;

namespace MicMute.Core.Actions;

/// <summary>Values available to actions as ${microphone.*} variables and MICMUTE_* environment variables.</summary>
public sealed record ActionContext(string Name, string FullName, MicState State, bool HotkeyTriggered)
{
    public bool IsMuted => State == MicState.Muted;

    public string StateText => State == MicState.Muted ? "Muted" : "Online";

    public string Substitute(string text) => text
        .Replace("${microphone.name}", Name, StringComparison.Ordinal)
        .Replace("${microphone.fullName}", FullName, StringComparison.Ordinal)
        .Replace("${microphone.state}", StateText, StringComparison.Ordinal)
        .Replace("${microphone.isMuted}", IsMuted ? "true" : "false", StringComparison.Ordinal)
        .Replace("${microphone.hotkeyTriggered}", HotkeyTriggered ? "true" : "false", StringComparison.Ordinal);

    public IReadOnlyDictionary<string, string> Environment => new Dictionary<string, string>
    {
        ["MICMUTE_MIC_NAME"] = Name,
        ["MICMUTE_MIC_FULLNAME"] = FullName,
        ["MICMUTE_MIC_STATE"] = StateText,
        ["MICMUTE_MIC_ISMUTED"] = IsMuted ? "true" : "false",
        ["MICMUTE_HOTKEY_TRIGGERED"] = HotkeyTriggered ? "true" : "false",
    };
}