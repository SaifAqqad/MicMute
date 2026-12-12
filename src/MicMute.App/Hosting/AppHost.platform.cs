using MicMute.App.Feedback;
using MicMute.Core.Config;
using MicMute.Core.Migration;
using MicMute.Core.Platform;
using MicMute.Core.Platform.Audio;
using MicMute.Integrations.OpenRgb;
using MicMute.Integrations.Voicemeeter;
using MicMute.Platform.Linux;
using MicMute.Platform.Linux.Shell;
using MicMute.Platform.MacOS;
using MicMute.Platform.Windows;
using MicMute.Platform.Windows.Lighting;
using MicMute.Platform.Windows.Shell;
using System.Runtime.Versioning;

namespace MicMute.App.Hosting;

/// <summary>Creating the platform layer and integrations for the current OS.</summary>
internal sealed partial class AppHost
{
    private Task<PlatformServices> CreatePlatformAsync(AppConfig config)
    {
        if (OperatingSystem.IsWindows())
        {
            return Task.FromResult(WindowsPlatform.Create(new AvaloniaOsd(), new AvaloniaOverlay()));
        }

        if (OperatingSystem.IsMacOS())
        {
            return Task.FromResult(MacPlatform.Create(new AvaloniaOsd(), new AvaloniaOverlay(), new SoftMuteVolumes(_state.SoftMutedVolumes, SaveStateInBackground)));
        }

        if (OperatingSystem.IsLinux())
        {
            return CreateLinuxPlatformAsync(config);
        }

        throw new PlatformNotSupportedException("MicMute runs on Windows, macOS and Linux.");
    }

    [SupportedOSPlatform("linux")]
    private async Task<PlatformServices> CreateLinuxPlatformAsync(AppConfig config)
    {
        var linux = await LinuxPlatform.CreateAsync(config, new LinuxPlatformOptions
        {
            Execute = request => _dispatcher.Invoke(() => _service.Execute(request)),
            Status = () => _dispatcher.Invoke(() => _service.GetStatus()),
            CustomOsd = new AvaloniaOsd(),
            X11Overlay = new AvaloniaOverlay(X11OverlaySupport.Limitation),
            LayerShellOverlay = surface => new LayerShellOverlay(surface),
        });
        _notifyDBus = linux.DBus.NotifyStatus;
        return linux.Services;
    }

    /// <summary>
    /// Run as an AppImage: puts this version in the menu entry an AppImage manager made for it, which
    /// still shows the version the manager installed when MicMute has updated itself since.
    /// </summary>
    [SupportedOSPlatform("linux")]
    private static void SyncAppImageMenuEntry()
    {
        if (Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } appImage)
        {
            _ = Task.Run(() => AppImageMenuEntry.SyncVersion(appImage, AppEntry.Version));
        }
    }

    [SupportedOSPlatform("linux")]
    private void SwapLinuxInput(LinuxHotkeyBackend backend)
    {
        _platform.Input.Stop();
        _platform.Input.Dispose();
        _platform.Input = LinuxPlatform.CreateInputAsync(backend).GetAwaiter().GetResult();
        _platform.Input.Start(_engine);
    }

    private void AddIntegrations(AppConfig config)
    {
        _platform.Lighting.Add(new OpenRgbLighting(config.Integrations.OpenRgb.Host, config.Integrations.OpenRgb.Port));
        if (OperatingSystem.IsWindows())
        {
            AddWindowsIntegrations(config);
        }
    }

    [SupportedOSPlatform("windows")]
    private void AddWindowsIntegrations(AppConfig config)
    {
        var voicemeeter = config.Integrations.Voicemeeter;
        if (voicemeeter.Enabled && VoicemeeterRemote.TryCreate(voicemeeter.Path) is { } remote)
        {
            _platform.TargetProviders.Add(new VoicemeeterTargetProvider(remote));
        }

        var aura = new AuraSyncLighting(Path.Combine(AppContext.BaseDirectory, "MicMute.AuraHelper.exe"));
        if (_platform.Tray is Win32Tray tray)
        {
            tray.Resumed += aura.OnResume;
        }

        _platform.Lighting.Insert(0, aura);
    }

    /// <summary>On Windows the migration maps VKs with the current keyboard layout and v1's display IDs.</summary>
    private LegacyImportOptions LegacyImportOptions() =>
        OperatingSystem.IsWindows()
            ? WindowsPlatform.LegacyImportOptions(_paths.ConfigDirectory)
            : new LegacyImportOptions { AssetDestinationDirectory = _paths.ConfigDirectory };

    /// <summary>Folders of v1's exe (from its start-on-boot task or shortcut), where its config.json lives.</summary>
    private static IEnumerable<string> LegacyInstallDirectories() =>
        OperatingSystem.IsWindows() ? WindowsAutostart.FindLegacyInstallDirectories() : [];

    private static bool IsProcessElevated() => OperatingSystem.IsWindows() && WindowsAutostart.IsProcessElevated();
}