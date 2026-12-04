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
    private string? _availableUpdate;

    /// <summary>Shows "Update available" in the tray menu; the app calls this after a background update check.</summary>
    public void SetAvailableUpdate(string? version)
    {
        _availableUpdate = version;
        UpdateTray();
    }

    private void UpdateTray()
    {
        if (_platform.Tray is not { IsAvailable: true } tray)
        {
            return;
        }

        var single = _controllers.Count == 1 ? _controllers[0] : null;
        var canToggle = single is not null && CanToggle(single);
        tray.Update(new TrayState(single?.State, BuildTooltip(single), BuildTrayMenu(), ClickToggles: canToggle));
    }

    private static bool CanToggle(MicrophoneController controller) => !controller.IsPushMode || controller.IsHybrid;

    private string BuildTooltip(MicrophoneController? single)
    {
        var lines = new List<string>();
        if (single is not null)
        {
            lines.Add($"Microphone {MicrophoneController.StateWord(single.State)}");
        }
        else if (_controllers.Count > 1)
        {
            lines.AddRange(_controllers.Select(c => $"{c.ShortName}: {MicrophoneController.StateWord(c.State)}"));
        }
        else
        {
            lines.Add("MicMute");
        }

        if (Config.Profiles.Count > 1 && ActiveProfile is { } profile)
        {
            lines.Add($"Profile: {profile.Name}");
        }

        if (HotkeysPaused)
        {
            lines.Add("Hotkeys paused");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private List<TrayMenuItem> BuildTrayMenu()
    {
        var items = new List<TrayMenuItem>();
        if (_controllers.Count == 1)
        {
            var controller = _controllers[0];
            items.Add(CanToggle(controller)
                ? new() { Id = "toggle", Text = MuteLabel(controller, "microphone"), IsDefault = true }
                : new() { Id = "toggle", Text = $"Microphone {MicrophoneController.StateWord(controller.State).ToLowerInvariant()} (push-to-talk)", Enabled = false });
        }
        else
        {
            for (var i = 0; i < _controllers.Count; i++)
            {
                var controller = _controllers[i];
                items.Add(new()
                {
                    Id = $"toggle:{i}", Text = MuteLabel(controller, controller.ShortName),
                    Enabled = CanToggle(controller) && controller.State != MicState.Unavailable,
                });
            }
        }

        items.Add(new TrayMenuItem { Id = "pause-hotkeys", Text = "Pause hotkeys", Checked = _pausedByUser });
        items.Add(TrayMenuItem.Separator());

        if (Config.Profiles.Count > 1)
        {
            items.Add(new TrayMenuItem
            {
                Id = "profiles", Text = "Profile",
                Children = Config.Profiles.Select(p => new TrayMenuItem
                {
                    Id = "profile:" + p.Name, Text = p.Name, Radio = true, Checked = p == ActiveProfile,
                }).ToList(),
            });
        }

        if (_overlayActive)
        {
            items.Add(new TrayMenuItem
            {
                Id = "overlay", Text = "Floating indicator",
                Children =
                [
                    new() { Id = "overlay:hide", Text = "Hide", Checked = _overlayHidden },
                    new() { Id = "overlay:move", Text = "Unlock to move", Checked = _overlayUnlocked },
                ],
            });
        }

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

        if (items[^1].IsSeparator is false)
        {
            items.Add(TrayMenuItem.Separator());
        }

        if (_availableUpdate is { } update)
        {
            items.Add(new TrayMenuItem { Id = "update", Text = $"Update to {update}…" });
        }

        items.Add(new TrayMenuItem
        {
            Id = "settings", Text = "Settings…",
            Alternate = new TrayMenuItem { Id = "config-file", Text = "Open config file" },
        });
        if (DebugMode)
        {
            items.Add(new TrayMenuItem { Id = "logs", Text = "View log" });
        }

        items.Add(new TrayMenuItem { Id = "exit", Text = "Quit MicMute" });
        return items;
    }

    private static string MuteLabel(MicrophoneController controller, string name) =>
        controller.State == MicState.Muted ? $"Unmute {name}" : $"Mute {name}";

    private void OnTrayActivated()
    {
        if (_controllers.Count == 1 && CanToggle(_controllers[0]))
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
            case "overlay:hide":
                SetOverlayHidden(!_overlayHidden);
                break;
            case "overlay:move":
                SetOverlayUnlocked(!_overlayUnlocked);
                break;
            case "update":
                Shell?.ShowAbout(checkForUpdates: true);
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
            case "logs":
                Shell?.ShowLogs();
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
                else if (id.StartsWith("toggle:", StringComparison.Ordinal)
                    && int.TryParse(id["toggle:".Length..], out var index) && index >= 0 && index < _controllers.Count
                    && CanToggle(_controllers[index]))
                {
                    _controllers[index].Toggle();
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