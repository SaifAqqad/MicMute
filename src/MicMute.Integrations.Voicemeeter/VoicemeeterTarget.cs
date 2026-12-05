using MicMute.Core;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Audio;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Integrations.Voicemeeter;

[SupportedOSPlatform("windows")]
internal sealed class VoicemeeterTarget : IMicrophoneTarget
{
    private readonly VoicemeeterRemote _remote;
    private readonly string _name;
    private readonly string _property;
    private readonly bool _inverted;
    private bool? _last;

    public VoicemeeterTarget(VoicemeeterRemote remote, string name, string? property)
    {
        _remote = remote;
        _name = name;
        // A1..B3 are routing switches: "muted" means the route is off (v1 VMRStripProperty).
        var isStrip = name.StartsWith("Strip", StringComparison.OrdinalIgnoreCase);
        _property = isStrip && !string.IsNullOrWhiteSpace(property) ? property.ToUpperInvariant() : "Mute";
        _inverted = _property != "Mute";
        _remote.ParametersChanged += OnChanged;
    }

    public string ShortName => _remote.GetString($"{_name}.Label") is { Length: > 0 } label ? label : _name;

    public string FullName => $"Voicemeeter {_name}";

    public bool IsMulti => false;

    public event Action<bool, int?>? Changed;

    public event Action? DevicesChanged
    {
        add { }
        remove { }
    }

    public bool? GetMuted() => _remote.Get($"{_name}.{_property}") is { } value ? (value >= 0.5f) ^ _inverted : null;

    public bool SetMuted(bool muted) => _remote.Set($"{_name}.{_property}", muted ^ _inverted ? 1f : 0f);

    /// <summary>Gain as a percentage of the fader range (-60 dB … +12 dB).</summary>
    public int? GetVolume() => _remote.Get($"{_name}.Gain") is { } db ? (int)Math.Round((db + 60) / 72 * 100) : null;

    public void SetVolume(int volume) => _remote.Set($"{_name}.Gain", (Math.Clamp(volume, 0, 100) / 100f * 72) - 60);

    public void Reset()
    {
    }

    public ILevelMeter? CreateLevelMeter() => null;

    private void OnChanged()
    {
        var muted = GetMuted();
        if (muted is null || muted == _last)
        {
            return;
        }

        _last = muted;
        Changed?.Invoke(muted.Value, GetVolume());
    }

    public void Dispose() => _remote.ParametersChanged -= OnChanged;
}