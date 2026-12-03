using Avalonia.Threading;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;
using MicMute.Core.Platform;

namespace MicMute.App.Services;

/// <summary>Connects the settings view models to the running app.</summary>
internal sealed partial class SettingsHost(AppHost host) : ISettingsHost
{
    public string Version => AppEntry.Version;

    public string ConfigPath => host.Paths.ConfigFile;

    public string PlatformName => $"{host.Services.Name} · {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";

    public KeyDisplayStyle KeyStyle => IsMacOS ? KeyDisplayStyle.MacOS : IsLinux ? KeyDisplayStyle.Linux : KeyDisplayStyle.Default;

    public bool IsWindows => OperatingSystem.IsWindows();

    public bool IsLinux => OperatingSystem.IsLinux();

    public bool IsMacOS => OperatingSystem.IsMacOS();

    public event Action? StatusChanged
    {
        add => host.StatusChanged += value;
        remove => host.StatusChanged -= value;
    }

    public IReadOnlyList<DeviceOption> GetMicrophoneOptions()
    {
        var options = new List<DeviceOption>
        {
            new(DeviceSelector.Default, "Default microphone"),
            new(DeviceSelector.All, "All microphones"),
        };
        try
        {
            foreach (var device in host.Services.Audio.GetCaptureDevices())
            {
                options.Add(new DeviceOption(DeviceSelector.Named(device.Name, device.Id), device.Name, device.IsDefault ? "Default" : null));
            }

            foreach (var provider in host.Services.TargetProviders)
            {
                options.AddRange(provider.ListTargets().Select(t => new DeviceOption(t.Selector, t.DisplayName)));
            }
        }
        catch (Exception ex)
        {
            Core.Diagnostics.Log.Warn("Settings", $"Can't list devices: {ex.Message}");
        }
        return options;
    }

    public IReadOnlyList<string> GetOutputDevices()
    {
        try
        {
            return host.Services.Audio.GetPlaybackDevices().Select(d => d.Name).ToList();
        }
        catch
        {
            return [];
        }
    }

    public IReadOnlyList<AppOption> GetRunningApps(bool includeBackground)
    {
        if (host.Services.Windows is not { } windows)
        {
            return [];
        }

        try
        {
            return windows.GetRunningApps(includeBackground)
                .GroupBy(a => a.ProcessName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Where(a => !string.IsNullOrWhiteSpace(a.ProcessName))
                .Select(a => new AppOption(a.ProcessName, string.IsNullOrWhiteSpace(a.Description ?? a.Title) ? a.ProcessName : $"{a.Description ?? a.Title} ({a.ProcessName})"))
                .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public string? ExplainUnsupported(HotkeyDefinition hotkey) => host.Services.Input.ExplainUnsupported(hotkey);

    /// <summary>Raw keys from the global input backend, plus keys typed into the settings window itself.</summary>
    public IDisposable StartRecording(Action<Key, bool> onKey)
    {
        void OnRaw(InputEvent e)
        {
            if (!e.IsRepeat)
            {
                Dispatcher.UIThread.Post(() => onKey(e.Key, e.IsDown));
            }
        }

        host.Engine.RawInput += OnRaw;
        host.Engine.Recording = true;
        Views.SettingsWindow.RecordingHandler = onKey;
        return new RecordingSubscription(() =>
        {
            host.Engine.Recording = false;
            host.Engine.RawInput -= OnRaw;
            Views.SettingsWindow.RecordingHandler = null;
        });
    }

    public void Save(AppConfig config) => host.ApplySettings(config);

    public MicState CurrentState
    {
        get
        {
            var status = host.CoreDispatcher.Invoke(() => host.Service.Controllers.Select(c => c.State).ToList());
            if (status.Count == 0 || status.All(s => s == MicState.Unavailable))
            {
                return MicState.Unavailable;
            }

            return status.Any(s => s == MicState.Online) ? MicState.Online : MicState.Muted;
        }
    }

    public string ActiveProfile => host.CoreDispatcher.Invoke(() => host.Service.ActiveProfile?.Name ?? string.Empty);

    public void ToggleMicrophone() =>
        host.CoreDispatcher.Post(() => host.Service.Execute(new Core.Commands.CommandRequest { Words = ["toggle"] }));

    public bool AutostartEnabled => host.Services.Autostart?.IsEnabled ?? false;

    public bool AutostartElevated => host.Services.Autostart?.IsElevated ?? false;

    public bool SupportsElevatedAutostart => host.Services.Autostart?.SupportsElevated ?? false;

    public string? SetAutostart(bool enabled, bool elevated) =>
        host.Services.Autostart?.SetEnabled(enabled, elevated, "--background") ?? "Not supported on this system.";

    public void OpenConfigFile() => host.OpenConfigFile();

    public void OpenUrl(string url) => AppHost.OpenPath(url);

    public void OpenLogs() => host.ShowLogs();

    public Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark) =>
        host.Services.Osd?.PickPositionAsync(osd, dark) ?? Task.FromResult<ScreenPosition?>(null);

    public MigrationReport? TakeMigrationReport() => host.TakeMigrationReport();

    public async Task<string?> CheckForUpdatesAsync()
    {
        try
        {
            var latest = await AppHost.LatestVersionAsync();
            if (latest is null)
            {
                return "Couldn't read the latest release.";
            }

            return AppHost.IsNewer(latest, Version)
                ? $"MicMute {latest} is available. Download it from GitHub or update with your package manager."
                : $"You're on the latest version ({Version}).";
        }
        catch (Exception ex)
        {
            return $"Couldn't check for updates: {ex.Message}";
        }
    }
}