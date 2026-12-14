using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Input;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Runtime;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core;

/// <summary>Linked apps and controllers, auto-exit and pause-hotkeys apps, and the admin-app notice.</summary>
public sealed partial class MicMuteService
{
    private void OnForegroundChanged(AppInfo? app)
    {
        if (_overlayActive)
        {
            _platform.Overlay?.BringToFront();
        }

        if (app is null || ActiveProfile is not { } profile)
        {
            return;
        }

        if (app.IsElevated && Config.NotifyForAdminApps && !IsElevated && app.ProcessName != _lastElevatedApp)
        {
            _lastElevatedApp = app.ProcessName;
            Log.Info(Source, $"Detected elevated app: {app.ProcessName} ({app.ProcessId})");
            _platform.Notifications?.Notify("MicMute", Localizer.Current.Get(StringsKeys.notify_adminApp));
        }

        if (profile.AutoExitApps.FirstOrDefault(app.Matches) is { } exitApp)
        {
            Log.Info(Source, $"Detected auto-exit app: {app.ProcessName} ({app.ProcessId}) matching '{exitApp}'");
            Shell?.Exit(0);
            return;
        }

        UpdatePauseForApp(app);
        CheckLinkedApps();
    }

    private void UpdatePauseForApp(AppInfo? app)
    {
        var paused = app is not null && ActiveProfile?.PauseHotkeysApps.Any(app.Matches) == true;
        if (paused == _pausedByApp)
        {
            return;
        }

        _pausedByApp = paused;
        _engine.Paused = HotkeysPaused;
        Log.Info(Source, paused ? $"Hotkeys paused while {app!.ProcessName} is focused" : "Hotkeys resumed");
        StatusChanged?.Invoke();
    }

    // Linked profiles the user switched away from while their app was running. They stay left
    // until those apps close, so the next launch switches again.
    private readonly HashSet<string> _dismissedLinked = new(StringComparer.Ordinal);

    /// <summary>A profile switch the user asked for (tray, CLI, settings): it wins over linked apps and controllers.</summary>
    public void SwitchProfileByUser(string name)
    {
        foreach (var profile in Config.Profiles.Where(p => HasLinks(p) && p.Name != name && IsLinkActive(p)))
        {
            if (_dismissedLinked.Add(profile.Name))
            {
                Log.Info(Source, $"Profile '{profile.Name}' stays off until its linked apps close and controllers disconnect");
            }
        }

        _dismissedLinked.Remove(name);
        _linkedProfile = null;
        SwitchProfile(name);
    }

    /// <summary>Starts or stops reading controllers to match the setting.</summary>
    private void UpdateGamepads()
    {
        if (_platform.Gamepads is not { } gamepads || !_started)
        {
            return;
        }

        if (Config.Hotkeys.Gamepads && !gamepads.IsRunning)
        {
            gamepads.Start(_engine);
        }
        else if (!Config.Hotkeys.Gamepads && gamepads.IsRunning)
        {
            gamepads.Stop();
            OnGamepadsChanged();
        }
    }

    private void OnGamepadsChanged()
    {
        CheckLinkedApps();
        StatusChanged?.Invoke();
    }

    /// <summary>Controllers connected now (none while reading them is turned off).</summary>
    public IReadOnlyList<GamepadInfo> ConnectedGamepads =>
        _platform.Gamepads is { IsRunning: true } gamepads ? gamepads.Connected : [];

    private void CheckLinkedApps()
    {
        if (_platform.Windows is null && _platform.Gamepads is null)
        {
            return;
        }

        _dismissedLinked.RemoveWhere(name => Config.FindProfile(name) is not { } p || !IsLinkActive(p));

        if (_linkedProfile is { } linked)
        {
            if (!IsLinkActive(linked))
            {
                Log.Info(Source, $"Linked apps and controllers of profile '{linked.Name}' are gone");
                _linkedProfile = null;
                SwitchProfile(Config.DefaultProfile);
            }
            return;
        }

        foreach (var profile in Config.Profiles.Where(p => HasLinks(p) && !_dismissedLinked.Contains(p.Name)))
        {
            if (IsLinkActive(profile))
            {
                Log.Info(Source, $"Detected linked app or controller for profile '{profile.Name}'");
                _linkedProfile = profile;
                if (ActiveProfile != profile)
                {
                    SwitchProfile(profile.Name);
                }

                return;
            }
        }
    }

    private static bool HasLinks(ProfileConfig profile) => profile.LinkedApps.Count > 0 || profile.LinkedGamepads.Count > 0;

    /// <summary>One of the profile's linked apps runs, or one of its linked controllers is connected.</summary>
    private bool IsLinkActive(ProfileConfig profile) =>
        (profile.LinkedApps.Count > 0 && _platform.Windows is { } windows && IsAnyRunning(windows, profile))
        || (profile.LinkedGamepads.Count > 0 && ConnectedGamepads.Any(g => profile.LinkedGamepads.Any(m => m.IsMatch(g))));

    private static bool IsAnyRunning(IWindowTracker windows, ProfileConfig profile)
    {
        var apps = windows.GetRunningApps(includeBackground: !profile.LinkedAppsForegroundOnly);
        return apps.Any(app => profile.LinkedApps.Any(app.Matches));
    }
}