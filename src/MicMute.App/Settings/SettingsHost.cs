using Avalonia.Threading;
using MicMute.App.Controls;
using MicMute.App.Hosting;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Microphones;
using MicMute.Core.Migration;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Settings;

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
            new(DeviceSelector.Default, Localizer.Current.Get(StringsKeys.mic_default)),
            new(DeviceSelector.All, Localizer.Current.Get(StringsKeys.mic_all)),
        };
        try
        {
            foreach (var device in host.Services.Audio.GetCaptureDevices())
            {
                options.Add(new DeviceOption(DeviceSelector.Named(device.Name, device.Id), device.Name, device.IsDefault ? Localizer.Current.Get(StringsKeys.mic_defaultDevice) : null));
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
                .Select(a => new AppOption(a.ProcessName, string.IsNullOrWhiteSpace(a.Description ?? a.Title) ? a.ProcessName : (a.Description ?? a.Title)!))
                .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public string? ExplainUnsupported(HotkeyDefinition hotkey) =>
        hotkey.IsGamepad ? ExplainGamepadUnsupported() : host.Services.Input.ExplainUnsupported(hotkey);

    /// <summary>Raw keys from the global input backend, plus keys typed into MicMute's own windows.</summary>
    public IDisposable StartRecording(Action<Key, bool> onKey)
    {
        void OnRaw(InputEvent e)
        {
            NoteRecordedGamepad(e);
            if (!e.IsRepeat)
            {
                Dispatcher.UIThread.Post(() => onKey(e.Key, e.IsDown));
            }
        }

        host.Engine.RawInput += OnRaw;
        host.Engine.Recording = true;
        RecordingInput.Handler = onKey;
        return new RecordingSubscription(() =>
        {
            host.Engine.Recording = false;
            host.Engine.RawInput -= OnRaw;
            RecordingInput.End();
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

    public IDisposable WatchMicrophoneLevel(IReadOnlyList<DeviceSelector> devices, Action<int> onLevel)
    {
        // Each microphone reports 25 times a second on its own thread, and loud input changes the
        // level every time: passing each one on kept the UI thread busy. Instead the UI takes the
        // loudest reading since its last look, at most 25 times a second and after input and
        // drawing. The loudest, not the latest: the idle mute and the activity dot count every
        // reading, so a short peak over the threshold must show too.
        const int None = -1;
        var loudest = None;
        var watch = host.CoreDispatcher.Invoke(() => host.Service.WatchLevel(devices, level =>
        {
            var seen = Volatile.Read(ref loudest);
            while (level > seen && Interlocked.CompareExchange(ref loudest, level, seen) is var actual && actual != seen)
            {
                seen = actual;
            }
        }));
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Background, (_, _) =>
        {
            if (Interlocked.Exchange(ref loudest, None) is var level and not None)
            {
                onLevel(level);
            }
        });
        timer.Start();
        return new RecordingSubscription(() =>
        {
            timer.Stop();
            host.CoreDispatcher.Post(watch.Dispose);
        });
    }

    public bool AutostartEnabled => host.Services.Autostart?.IsEnabled ?? false;

    public bool AutostartElevated => host.Services.Autostart?.IsElevated ?? false;

    public bool SupportsElevatedAutostart => host.Services.Autostart?.SupportsElevated ?? false;

    public bool HasSystemOsd => host.Services.Osd?.HasSystemOsd ?? false;

    public string? OverlayUnavailableReason => host.Services.Overlay?.UnsupportedReason;

    public string? OverlayLimitation => host.Services.Overlay is { IsSupported: true } overlay ? overlay.Limitation : null;

    public bool OverlayOverFullscreenIsOptional => host.Services.Overlay?.OverFullscreenIsOptional ?? false;

    // SetEnabled returns null on success, so "?." + "??" would report every success as unsupported.
    public string? SetAutostart(bool enabled, bool elevated) =>
        host.Services.Autostart is { } autostart
            ? autostart.SetEnabled(enabled, elevated, "--background")
            : Localizer.Current.Get(StringsKeys.general_autostartUnsupported);

    public void OpenConfigFile() => host.OpenConfigFile();

    public void ShowSetup() => host.ShowSetup();

    public void OpenUrl(string url) => AppHost.OpenPath(url);

    public void OpenLogs() => host.ShowLogs();

    public Task<ScreenPosition?> PickOsdPositionAsync(OsdConfig osd, bool dark) =>
        host.Services.Osd?.PickPositionAsync(osd, dark) ?? Task.FromResult<ScreenPosition?>(null);

    public void PreviewOsd(OsdConfig osd, bool muted) => host.CoreDispatcher.Post(() =>
    {
        var state = muted ? MicState.Muted : MicState.Online;
        host.Services.Osd?.Show(new OsdRequest(
            MicrophoneController.MicrophoneStateText(state), muted ? OsdAccent.Muted : OsdAccent.Unmuted, state, osd, host.Service.IsDarkTheme));
    });

    public string? ImportLegacyConfig(string path) => host.ImportLegacyConfig(path);

    public MigrationReport? TakeMigrationReport() => host.TakeMigrationReport();
}