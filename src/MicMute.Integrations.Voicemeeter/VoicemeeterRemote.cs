using MicMute.Core;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Microphones;
using MicMute.Core.Platform;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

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
        {
            throw new InvalidOperationException($"VBVMR_Login failed ({result})");
        }

        if (result == 1)
        {
            Log.Warn(Source, "Voicemeeter isn't running yet");
        }

        _isDirty(); // first call primes the parameter cache
        _poll = new Timer(_ => Poll(), null, 20, 20);
    }

    /// <summary>Raised (thread pool) when any parameter changed.</summary>
    public event Action? ParametersChanged;

    public static VoicemeeterRemote? TryCreate(string? folder)
    {
        var path = FindDll(folder);
        if (path is null || !NativeLibrary.TryLoad(path, out var library))
        {
            return null;
        }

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
        {
            return Path.Combine(folder, "VoicemeeterRemote64.dll");
        }

        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\VB:Voicemeeter {17359A74-1236-5467}");
            if (key?.GetValue("UninstallString") is string uninstall && Path.GetDirectoryName(uninstall.Trim('"')) is { } dir
                && File.Exists(Path.Combine(dir, "VoicemeeterRemote64.dll")))
            {
                return Path.Combine(dir, "VoicemeeterRemote64.dll");
            }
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
            {
                return _getType(&type) == 0 ? type : 0;
            }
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
            {
                return _getFloat(p, &value) == 0 ? value : null;
            }
        }
    }

    public bool Set(string parameter, float value)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(parameter + "\0");
        lock (_lock)
        {
            fixed (byte* p = bytes)
            {
                return _setFloat(p, value) == 0;
            }
        }
    }

    public string? GetString(string parameter)
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(parameter + "\0");
        var buffer = stackalloc char[512];
        lock (_lock)
        {
            fixed (byte* p = bytes)
            {
                return _getStringW(p, buffer) == 0 ? new string(buffer) : null;
            }
        }
    }

    private void Poll()
    {
        int dirty;
        lock (_lock)
        {
            dirty = _isDirty();
        }

        if (dirty == 1)
        {
            ParametersChanged?.Invoke();
        }
    }

    public void Dispose()
    {
        _poll.Dispose();
        lock (_lock)
        {
            _logout();
        }

        NativeLibrary.Free(_library);
    }
}