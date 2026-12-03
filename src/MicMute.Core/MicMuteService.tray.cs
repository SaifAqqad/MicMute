using MicMute.Core.Actions;
using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Microphones;
using MicMute.Core.Platform;
using MicMute.Core.Runtime;

namespace MicMute.Core;

/// <summary>The tray / menu-bar menu and its items.</summary>
public sealed partial class MicMuteService
{
    private void UpdateTray()
    {
        if (_platform.Tray is not { IsAvailable: true } tray)
        {
            return;
        }

        var single = _controllers.Count == 1 ? _controllers[0] : null;
        var canToggle = single is not null && (!single.IsPushMode || single.IsHybrid);
        var state = single?.State;
        var tooltip = single is null
            ? "MicMute"
            : $"Microphone {MicrophoneController.StateWord(single.State)}";
        tray.Update(new TrayState(state, tooltip, BuildTrayMenu(canToggle), ClickToggles: canToggle));
    }

    private List<TrayMenuItem> BuildTrayMenu(bool canToggle)
    {
        var items = new List<TrayMenuItem>
        {
            new() { Id = "toggle", Text = "Toggle microphone", Enabled = canToggle, IsDefault = canToggle },
            new()
            {
                Id = "profiles", Text = "Profile",
                Children = Config.Profiles.Select(p => new TrayMenuItem
                {
                    Id = "profile:" + p.Name, Text = p.Name, Radio = true, Checked = p == ActiveProfile,
                }).ToList(),
            },
        };

        if (ActiveProfile?.Actions.Any(a => a is AuraSyncActionConfig or OpenRgbActionConfig) == true
            && _platform.Lighting.FirstOrDefault(l => l.IsAvailable) is { } lighting)
        {
            items.Add(new TrayMenuItem
            {
                Id = "lighting", Text = lighting.Kind == "AuraSync" ? "Aura Sync" : "RGB lighting",
                Children =
                [
                    new() { Id = "lighting:pause", Text = "Pause", Checked = lighting.IsPaused },
                    new() { Id = "lighting:reset", Text = "Reset" },
                ],
            });
        }

        items.Add(new TrayMenuItem
        {
            Id = "settings", Text = "Settings…",
            Alternate = new TrayMenuItem { Id = "config-file", Text = "Open config file" },
        });
        items.Add(TrayMenuItem.Separator());
        items.Add(new TrayMenuItem { Id = "pause-hotkeys", Text = "Pause hotkeys", Checked = HotkeysPaused });
        if (_platform.Autostart is { } autostart)
        {
            items.Add(new TrayMenuItem { Id = "startup", Text = "Launch at login", Checked = autostart.IsEnabled });
        }

        if (DebugMode)
        {
            items.Add(new TrayMenuItem
            {
                Id = "debug", Text = "Debug",
                Children = [new() { Id = "logs", Text = "View log" }, new() { Id = "list-hotkeys", Text = "Log hotkeys" }],
            });
        }
        items.Add(new TrayMenuItem { Id = "updates", Text = "Check for updates" });
        items.Add(new TrayMenuItem { Id = "help", Text = "Help", Alternate = new TrayMenuItem { Id = "logs", Text = "Show logs" } });
        items.Add(new TrayMenuItem { Id = "about", Text = "About" });
        items.Add(new TrayMenuItem { Id = "reload", Text = "Reload" });
        items.Add(new TrayMenuItem { Id = "exit", Text = "Exit" });
        return items;
    }

    private void OnTrayActivated()
    {
        if (_controllers.Count == 1 && (!_controllers[0].IsPushMode || _controllers[0].IsHybrid))
        {
            _controllers[0].Toggle();
        }
    }

    private void OnTrayItem(string id, bool alternate)
    {
        switch (id)
        {
            case "toggle":
                OnTrayActivated();
                break;
            case "settings" when !alternate:
                Shell?.ShowSettings();
                break;
            case "settings":
            case "config-file":
                Shell?.OpenConfigFile();
                break;
            case "pause-hotkeys":
                SetHotkeysPaused(!_pausedByUser);
                break;
            case "startup":
                if (_platform.Autostart is { } autostart)
                {
                    var error = autostart.SetEnabled(!autostart.IsEnabled, autostart.IsElevated, "--background");
                    if (error is not null)
                    {
                        _platform.Notifications?.Notify("MicMute", $"Couldn't change start on boot: {error}");
                    }
                }
                UpdateTray();
                break;
            case "lighting:pause":
                foreach (var light in _platform.Lighting)
                {
                    light.IsPaused = !light.IsPaused;
                }

                if (_platform.Lighting.All(l => !l.IsPaused) && _controllers.Count > 0)
                {
                    RunActions(_controllers[0], hotkeyTriggered: false);
                }

                UpdateTray();
                break;
            case "lighting:reset":
                foreach (var light in _platform.Lighting)
                {
                    light.Reset();
                }

                break;
            case "list-hotkeys":
                foreach (var c in _controllers)
                {
                    Log.Info(Source, $"{c.FullName}: {c.Config.Mode} {c.Config.MuteHotkey} {c.Config.UnmuteHotkey}");
                }

                break;
            case "logs":
                Shell?.ShowLogs();
                break;
            case "help" when alternate:
                Shell?.ShowLogs();
                break;
            case "help":
                Shell?.OpenHelp();
                break;
            case "updates":
                Shell?.ShowAbout(checkForUpdates: true);
                break;
            case "about":
                Shell?.ShowAbout();
                break;
            case "reload":
                ApplyConfig(Config);
                break;
            case "exit":
                Shell?.Exit();
                break;
            default:
                if (id.StartsWith("profile:", StringComparison.Ordinal))
                {
                    _linkedProfile = null;
                    SwitchProfile(id["profile:".Length..]);
                }
                break;
        }
    }

    public void SetHotkeysPaused(bool paused)
    {
        _pausedByUser = paused;
        _engine.Paused = HotkeysPaused;
        Log.Info(Source, paused ? "Hotkeys paused" : "Hotkeys resumed");
        UpdateTray();
        StatusChanged?.Invoke();
    }
}