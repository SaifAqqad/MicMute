using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using MicMute.Core;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;

namespace MicMute.Integrations.Voicemeeter;

/// <summary>VoicemeeterRemote64.dll (free for any use since 2021), loaded at runtime.</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class VoicemeeterRemote : IDisposable
{
    private const string Source = "Voicemeeter";
    private readonly nint _library;
    private readonly delegate* unmanaged<int> _login;
    private readonly delegate* unmanaged<int> _logout;
    private readonly delegate* unmanaged<int*, int> _getType;
    private readonly delegate* unmanaged<int> _isDirty;
    private readonly delegate* unmanaged<byte*, float*, int> _getFloat;
    private readonly delegate* unmanaged<byte*, float, int> _setFloat;
    private readonly delegate* unmanaged<byte*, char*, int> _getStringW;
    private readonly Lock _lock = new();
    private readonly Timer _poll;

    private VoicemeeterRemote(nint library)
    {
        _library = library;
        _login = (delegate* unmanaged<int>)NativeLibrary.GetExport(library, "VBVMR_Login");
        _logout = (delegate* unmanaged<int>)NativeLibrary.GetExport(library, "VBVMR_Logout");
        _getType = (delegate* unmanaged<int*, int>)NativeLibrary.GetExport(library, "VBVMR_GetVoicemeeterType");
        _isDirty = (delegate* unmanaged<int>)NativeLibrary.GetExport(library, "VBVMR_IsParametersDirty");
        _getFloat = (delegate* unmanaged<byte*, float*, int>)NativeLibrary.GetExport(library, "VBVMR_GetParameterFloat");
        _setFloat = (delegate* unmanaged<byte*, float, int>)NativeLibrary.GetExport(library, "VBVMR_SetParameterFloat");
        _getStringW = (delegate* unmanaged<byte*, char*, int>)NativeLibrary.GetExport(library, "VBVMR_GetParameterStringW");
        var result = _login();
        if (result < 0)
            throw new InvalidOperationException($"VBVMR_Login failed ({result})");
        if (result == 1)
            Log.Warn(Source, "Voicemeeter isn't running yet");
        _isDirty(); // first call primes the parameter cache
        _poll = new Timer(_ => Poll(), null, 20, 20);
    }

    /// <summary>Raised (thread pool) when any parameter changed.</summary>
    public event Action? ParametersChanged;

    public static VoicemeeterRemote? TryCreate(string? folder)
    {
        var path = FindDll(folder);
        if (path is null || !NativeLibrary.TryLoad(path, out var library))
            return null;
        try
        {
            return new VoicemeeterRemote(library);
        }
        catch (Exception ex)
        {
            Log.Warn(Source, ex.Message);
            return null;
        }
    }

    /// <summary>The DLL next to the configured folder, else the folder from Voicemeeter's uninstall key.</summary>
    public static string? FindDll(string? folder)
    {
        if (!string.IsNullOrWhiteSpace(folder) && File.Exists(Path.Combine(folder, "VoicemeeterRemote64.dll")))
            return Path.Combine(folder, "VoicemeeterRemote64.dll");
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\VB:Voicemeeter {17359A74-1236-5467}");
            if (key?.GetValue("UninstallString") is string uninstall && Path.GetDirectoryName(uninstall.Trim('"')) is { } dir
                && File.Exists(Path.Combine(dir, "VoicemeeterRemote64.dll")))
                return Path.Combine(dir, "VoicemeeterRemote64.dll");
        }
        return null;
    }

    /// <summary>1 Standard (3 strips, 2 buses), 2 Banana (5, 5), 3 Potato (8, 8).</summary>
    public int Type
    {
        get
        {
            int type;
            lock (_lock)
                return _getType(&type) == 0 ? type : 0;
        }
    }

    public (int Strips, int Buses, int PhysicalBuses) Layout => Type switch
    {
        1 => (3, 2, 1),
        2 => (5, 5, 3),
        3 => (8, 8, 5),
        _ => (0, 0, 0),
    };

    public float? Get(string parameter)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(parameter + "\0");
        float value;
        lock (_lock)
        {
            fixed (byte* p = bytes)
                return _getFloat(p, &value) == 0 ? value : null;
        }
    }

    public bool Set(string parameter, float value)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(parameter + "\0");
        lock (_lock)
        {
            fixed (byte* p = bytes)
                return _setFloat(p, value) == 0;
        }
    }

    public string? GetString(string parameter)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(parameter + "\0");
        var buffer = stackalloc char[512];
        lock (_lock)
        {
            fixed (byte* p = bytes)
                return _getStringW(p, buffer) == 0 ? new string(buffer) : null;
        }
    }

    private void Poll()
    {
        int dirty;
        lock (_lock)
            dirty = _isDirty();
        if (dirty == 1)
            ParametersChanged?.Invoke();
    }

    public void Dispose()
    {
        _poll.Dispose();
        lock (_lock)
            _logout();
        NativeLibrary.Free(_library);
    }
}

/// <summary>Voicemeeter strips and buses as MicMute microphones (selectors "Strip[0]" / "Bus[1]").</summary>
[SupportedOSPlatform("windows")]
public sealed class VoicemeeterTargetProvider(VoicemeeterRemote remote) : IMicrophoneTargetProvider
{
    public bool CanCreate(DeviceSelector selector) => selector.Kind == DeviceKind.Voicemeeter;

    public IMicrophoneTarget Create(DeviceSelector selector) => new VoicemeeterTarget(remote, selector.Name ?? "Strip[0]", selector.Property);

    public IEnumerable<(DeviceSelector Selector, string DisplayName)> ListTargets()
    {
        var (strips, buses, physical) = remote.Layout;
        for (var i = 0; i < strips; i++)
            yield return (new DeviceSelector { Kind = DeviceKind.Voicemeeter, Name = $"Strip[{i}]" }, $"Voicemeeter - {Label($"Strip[{i}]")}");
        // v1 listed only virtual buses.
        for (var i = physical; i < buses; i++)
            yield return (new DeviceSelector { Kind = DeviceKind.Voicemeeter, Name = $"Bus[{i}]" }, $"Voicemeeter - {Label($"Bus[{i}]")}");
    }

    public IEnumerable<IMicrophoneTarget> CreateAllTargets()
    {
        var (strips, _, _) = remote.Layout;
        for (var i = 0; i < strips; i++)
            yield return new VoicemeeterTarget(remote, $"Strip[{i}]", null);
    }

    private string Label(string name) => remote.GetString($"{name}.Label") is { Length: > 0 } label ? label : name;
}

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
            return;
        _last = muted;
        Changed?.Invoke(muted.Value, GetVolume());
    }

    public void Dispose() => _remote.ParametersChanged -= OnChanged;
}
