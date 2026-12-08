using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Lighting;

/// <summary>
/// ASUS Aura Sync through the MicMute.AuraHelper child process (same design as v1's AuraService):
/// slow or hung SDK calls never affect hotkeys. Restarted when it dies; reset after resume from sleep.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class AuraSyncLighting : ILightingService
{
    private const string Source = "AuraSync";
    private readonly string _helperPath;
    private Process? _process;
    private string? _lastColor;
    private bool _paused;

    public AuraSyncLighting(string helperPath)
    {
        _helperPath = helperPath;
    }

    /// <summary>Call after resume from sleep: the Aura service loses control (v1 reset it too).</summary>
    public void OnResume() => Task.Delay(2000).ContinueWith(_ => Reset());

    public string Kind => "AuraSync";

    /// <summary>The Aura SDK COM server is registered (Armoury Crate / Lighting Service installed).</summary>
    public bool IsAvailable => File.Exists(_helperPath) && Registry.ClassesRoot.OpenSubKey("aura.sdk.1") is { } key && Dispose(key);

    private static bool Dispose(RegistryKey key)
    {
        key.Dispose();
        return true;
    }

    public bool IsPaused
    {
        get => _paused;
        set
        {
            _paused = value;
            Send(value ? """{"cmd":"pause"}""" : null);
            if (!value && _lastColor is not null)
            {
                SetColor(_lastColor);
            }
        }
    }

    /// <summary>Aura colors every device the same, so the last request's color wins.</summary>
    public void SetColors(IReadOnlyList<LightingRequest> requests)
    {
        if (requests.Count > 0)
        {
            SetColor(requests[^1].Color);
        }
    }

    private void SetColor(string hexColor)
    {
        _lastColor = hexColor;
        if (!_paused)
        {
            Send($$"""{"cmd":"color","color":"{{hexColor}}"}""");
        }
    }

    public void Reset()
    {
        Send("""{"cmd":"reset"}""");
        if (_lastColor is not null && !_paused)
        {
            SetColor(_lastColor);
        }
    }

    private void Send(string? line)
    {
        if (line is null)
        {
            return;
        }

        try
        {
            EnsureStarted();
            _process!.StandardInput.WriteLine(line);
            _process.StandardInput.Flush();
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Aura helper unavailable: {ex.Message}");
            _process = null;
        }
    }

    private void EnsureStarted()
    {
        if (_process is { HasExited: false })
        {
            return;
        }

        _process = Process.Start(new ProcessStartInfo(_helperPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        }) ?? throw new InvalidOperationException("Can't start the Aura helper");
        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            Log.Debug(Source, e.Data);
        };
        _process.BeginOutputReadLine();
        Log.Info(Source, $"Started Aura helper (PID {_process.Id})");
    }

    public void Dispose()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.StandardInput.WriteLine("""{"cmd":"stop"}""");
                if (!_process.WaitForExit(1000))
                {
                    _process.Kill();
                }
            }
        }
        catch
        {
        }
    }
}