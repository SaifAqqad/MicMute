using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Runtime;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core;

/// <summary>Linked apps, auto-exit and pause-hotkeys apps, the admin-app notice and AFK.</summary>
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

    /// <summary>A profile switch the user asked for (tray, CLI, settings): it wins over linked apps.</summary>
    public void SwitchProfileByUser(string name)
    {
        if (_platform.Windows is { } windows)
        {
            foreach (var profile in Config.Profiles.Where(p => p.LinkedApps.Count > 0 && p.Name != name && IsAnyRunning(windows, p)))
            {
                if (_dismissedLinked.Add(profile.Name))
                {
                    Log.Info(Source, $"Profile '{profile.Name}' stays off until its linked apps close");
                }
            }
        }

        _dismissedLinked.Remove(name);
        _linkedProfile = null;
        SwitchProfile(name);
    }

    private void CheckLinkedApps()
    {
        if (_platform.Windows is not { } windows)
        {
            return;
        }

        _dismissedLinked.RemoveWhere(name => Config.FindProfile(name) is not { } p || !IsAnyRunning(windows, p));

        if (_linkedProfile is { } linked)
        {
            if (!IsAnyRunning(windows, linked))
            {
                Log.Info(Source, $"Linked app closed: {string.Join(", ", linked.LinkedApps)}");
                _linkedProfile = null;
                SwitchProfile(Config.DefaultProfile);
            }
            return;
        }

        foreach (var profile in Config.Profiles.Where(p => p.LinkedApps.Count > 0 && !_dismissedLinked.Contains(p.Name)))
        {
            if (IsAnyRunning(windows, profile))
            {
                Log.Info(Source, $"Detected linked app for profile '{profile.Name}'");
                _linkedProfile = profile;
                if (ActiveProfile != profile)
                {
                    SwitchProfile(profile.Name);
                }

                return;
            }
        }
    }

    private static bool IsAnyRunning(IWindowTracker windows, ProfileConfig profile)
    {
        var apps = windows.GetRunningApps(includeBackground: !profile.LinkedAppsForegroundOnly);
        return apps.Any(app => profile.LinkedApps.Any(app.Matches));
    }

    private bool _wasIdle;

    private void CheckIdle()
    {
        if (ActiveProfile is not { AfkTimeoutMs: > 0 } profile || _platform.Idle?.GetIdleTime() is not { } idle)
        {
            return;
        }

        if (idle.TotalMilliseconds < profile.AfkTimeoutMs)
        {
            if (_wasIdle)
            {
                Log.Info(Source, "Idling ended");
            }

            _wasIdle = false;
            return;
        }

        if (!_wasIdle)
        {
            Log.Info(Source, $"Detected idling for {idle.TotalSeconds:0} s");
        }

        _wasIdle = true;
        foreach (var controller in _controllers.Where(c => !c.IsPushMode))
        {
            controller.SetMuted(true);
        }
    }
}