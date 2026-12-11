using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Microphones;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Runtime;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MicMute.Core;

public sealed partial class MicMuteService
{
    private const int UsageError = 64;
    private readonly Dictionary<MicrophoneController, IDisposable> _commandPttTimers = [];

    /// <summary>Runs a CLI/IPC/DBus command on the core thread.</summary>
    public CommandResponse Execute(CommandRequest request)
    {
        try
        {
            Log.Debug(Source, $"Command: {request}");
            return request.Verb switch
            {
                "toggle" => MicCommand(request, (c, feedback) => c.Toggle(true, feedback)),
                "mute" => MicCommand(request, (c, feedback) => c.SetMuted(true, true, feedback)),
                "unmute" => MicCommand(request, (c, feedback) => c.SetMuted(false, true, feedback)),
                "ptt" => PttCommand(request),
                "profile" => ProfileCommand(request),
                "devices" => DevicesCommand(request),
                "status" => StatusCommand(request),
                "overlay" => OverlayCommand(request.Word(1) ?? "toggle"),
                "osd" => OsdCommand(request),
                "hotkeys" => HotkeysCommand(request),
                "settings" => UiCommand(() => Shell?.ShowSettings(request.Get("page"))),
                "config" => ConfigCommand(request),
                "logs" => CommandResponse.Ok(Log.ExportText(maskUserName: false)),
                "reload" => UiCommand(() => ApplyConfig(Config)),
                "quit" or "exit" => UiCommand(() => Shell?.Exit()),
                _ => CommandResponse.Fail($"Unknown command '{request.Verb}'. Run 'micmute --help'.", UsageError),
            };
        }
        catch (Exception ex)
        {
            Log.Error(Source, $"Command '{request}' failed", ex);
            return CommandResponse.Fail(ex.Message);
        }
    }

    private static bool Feedback(CommandRequest request) => !request.Has("quiet");

    private CommandResponse MicCommand(CommandRequest request, Action<MicrophoneController, bool> action)
    {
        var (controllers, error) = ResolveMics(request);
        if (error is not null)
        {
            return error;
        }
        // Only the first microphone gives feedback, like a shared hotkey.
        for (var i = 0; i < controllers.Count; i++)
        {
            action(controllers[i], i == 0 && Feedback(request));
        }

        return StatusResponse(request, controllers);
    }

    private CommandResponse PttCommand(CommandRequest request)
    {
        // "hybrid" is the earlier name of "auto"; scripts may still use it.
        var auto = request.Word(1)?.ToLowerInvariant() is "auto" or "hybrid";
        var phase = (auto ? request.Word(2) : request.Word(1))?.ToLowerInvariant();
        if (phase is not ("press" or "release"))
        {
            return CommandResponse.Fail("Usage: micmute ptt [auto] press|release [--mic <selector>]", UsageError);
        }

        var (controllers, error) = ResolveMics(request);
        if (error is not null)
        {
            return error;
        }

        var pushToMute = string.Equals(request.Get("mode"), "ptm", StringComparison.OrdinalIgnoreCase);
        var noDelay = request.Has("no-delay");
        var now = _dispatcher.NowMs;

        foreach (var controller in controllers)
        {
            if (_commandPttTimers.Remove(controller, out var timer))
            {
                timer.Dispose();
            }

            if (controller.IsPushMode && (!auto || controller.IsAuto))
            {
                if (phase == "press")
                {
                    controller.PushPressed(now, Feedback(request));
                }
                else if (noDelay)
                {
                    controller.SetMuted(controller.IdleMuted, true, Feedback(request));
                }
                else
                {
                    controller.PushReleased(now, Feedback(request));
                }
            }
            else if (auto)
            {
                // Toggle-mode microphone driven like an Auto key.
                if (phase == "press")
                {
                    controller.Toggle(true, Feedback(request));
                }
            }
            else
            {
                var muteWhileHeld = pushToMute;
                if (phase == "press")
                {
                    controller.SetMuted(muteWhileHeld, true, Feedback(request));
                }
                else
                {
                    var delay = noDelay ? 0 : controller.Options.ReleaseDelayMs;
                    var target = controller;
                    var feedback = Feedback(request);
                    if (delay == 0)
                    {
                        controller.SetMuted(!muteWhileHeld, true, feedback);
                    }
                    else
                    {
                        _commandPttTimers[controller] = _dispatcher.Schedule(TimeSpan.FromMilliseconds(delay), () => target.SetMuted(!muteWhileHeld, true, feedback));
                    }
                }
            }

            // Safety net when the release never arrives (e.g. the keybinding tool crashed).
            if (phase == "press" && int.TryParse(request.Get("timeout"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var timeoutMs) && timeoutMs > 0)
            {
                var target = controller;
                _commandPttTimers[controller] = _dispatcher.Schedule(TimeSpan.FromMilliseconds(timeoutMs), () =>
                {
                    Log.Info(Source, "PTT timeout reached; releasing");
                    if (target.IsPushMode)
                    {
                        target.SetMuted(target.IdleMuted);
                    }
                    else
                    {
                        target.SetMuted(!pushToMute);
                    }
                });
            }
        }

        return StatusResponse(request, controllers);
    }

    private CommandResponse ProfileCommand(CommandRequest request)
    {
        var arg = request.Words.Count > 1 ? string.Join(' ', request.Words.Skip(1)) : "list";
        var names = Config.Profiles.Select(p => p.Name).ToList();
        var index = ActiveProfile is null ? 0 : names.IndexOf(ActiveProfile.Name);

        string? target = arg.ToLowerInvariant() switch
        {
            "list" => null,
            "next" => names[(index + 1) % names.Count],
            "previous" or "prev" => names[(index - 1 + names.Count) % names.Count],
            "default" => Config.DefaultProfile,
            _ => names.FirstOrDefault(n => n == arg) ?? names.FirstOrDefault(n => n.Equals(arg, StringComparison.OrdinalIgnoreCase)),
        };

        if (arg.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            if (request.Has("json"))
            {
                return CommandResponse.Ok(JsonSerializer.Serialize(GetStatus(), CommandJsonContext.Default.StatusSnapshot));
            }

            var text = new StringBuilder();
            foreach (var name in names)
            {
                text.AppendLine($"{(name == ActiveProfile?.Name ? "*" : " ")} {name}{(name == Config.DefaultProfile ? " (default)" : string.Empty)}");
            }

            return CommandResponse.Ok(text.ToString().TrimEnd());
        }

        if (target is null)
        {
            return CommandResponse.Fail($"Profile '{arg}' not found. Profiles: {string.Join(", ", names)}");
        }

        SwitchProfileByUser(target);
        return CommandResponse.Ok($"Profile: {target}");
    }

    private CommandResponse DevicesCommand(CommandRequest request)
    {
        var devices = _platform.Audio.GetCaptureDevices().Select(d => new DeviceInfo
        {
            Id = d.Id,
            Name = d.Name,
            IsDefault = d.IsDefault,
            Muted = _platform.Audio.TryGetMute(d.Id, out var muted) ? muted : null,
            Volume = _platform.Audio.TryGetVolume(d.Id, out var volume) ? volume : null,
        }).ToList();

        if (request.Has("json"))
        {
            return CommandResponse.Ok(JsonSerializer.Serialize(devices, CommandJsonContext.Default.ListDeviceInfo));
        }

        var text = new StringBuilder();
        foreach (var d in devices)
        {
            text.AppendLine($"{(d.IsDefault ? "*" : " ")} {d.Name}  [{(d.Muted == true ? "muted" : d.Muted == false ? "unmuted" : "?")}{(d.Volume is { } v ? $", {v}%" : string.Empty)}]  {d.Id}");
        }

        return CommandResponse.Ok(text.ToString().TrimEnd());
    }

    private CommandResponse StatusCommand(CommandRequest request)
    {
        var (controllers, error) = request.Has("mic") ? ResolveMics(request) : (_controllers.ToList(), null);
        return error ?? StatusResponse(request, controllers, always: true);
    }

    private CommandResponse StatusResponse(CommandRequest request, IReadOnlyList<MicrophoneController> controllers, bool always = false)
    {
        var status = GetStatus();
        var aggregate = AggregateState(controllers.Select(c => c.State).ToList());
        var exitCode = aggregate switch
        {
            "unmuted" => 0,
            "muted" => 1,
            _ => 2,
        };

        string? output = null;
        if (request.Has("json"))
        {
            output = JsonSerializer.Serialize(status, CommandJsonContext.Default.StatusSnapshot);
        }
        else if (always || request.Verb is "toggle" or "mute" or "unmute")
        {
            output = controllers.Count == 1
                ? $"{controllers[0].FullName}: {StateName(controllers[0].State)}"
                : string.Join(Environment.NewLine, controllers.Select(c => $"{c.FullName}: {StateName(c.State)}"));
        }

        // Only "status" reports the state through the exit code; other commands succeed with 0.
        return new CommandResponse { ExitCode = request.Verb == "status" ? exitCode : 0, Output = output, Status = status };
    }

    private CommandResponse OverlayCommand(string action)
    {
        if (_platform.Overlay is not { IsSupported: true } overlay)
        {
            return CommandResponse.Fail(_platform.Overlay?.UnsupportedReason ?? "The overlay isn't available on this desktop.");
        }

        switch (action.ToLowerInvariant())
        {
            case "show" when _overlayActive:
                SetOverlayHidden(false);
                break;
            case "show":
                if (ActiveProfile is { } p && _controllers.Count == 1)
                {
                    ShowOverlay(overlay, p.Overlay, _controllers[0].State);
                    UpdateTray();
                }

                break;
            case "hide":
                SetOverlayHidden(true);
                break;
            case "toggle":
                SetOverlayHidden(!_overlayHidden);
                break;
            case "lock":
                SetOverlayUnlocked(false);
                break;
            case "unlock":
                SetOverlayUnlocked(true);
                break;
            default:
                return CommandResponse.Fail("Usage: micmute overlay show|hide|toggle|lock|unlock", UsageError);
        }
        return CommandResponse.Ok();
    }

    private CommandResponse OsdCommand(CommandRequest request)
    {
        var text = string.Join(' ', request.Words.Skip(1));
        if (string.IsNullOrWhiteSpace(text))
        {
            return CommandResponse.Fail("Usage: micmute osd \"<text>\" [--state muted|unmuted|info]", UsageError);
        }

        var accent = request.Get("state")?.ToLowerInvariant() switch
        {
            "muted" => OsdAccent.Muted,
            "unmuted" or "online" => OsdAccent.Unmuted,
            _ => OsdAccent.Info,
        };
        if (_platform.Osd is { } osd && ActiveProfile is { } profile)
        {
            osd.Show(new OsdRequest(text, accent, null, profile.Osd, IsDarkTheme));
        }

        return CommandResponse.Ok();
    }

    private CommandResponse HotkeysCommand(CommandRequest request)
    {
        switch (request.Word(1)?.ToLowerInvariant())
        {
            case "pause":
                SetHotkeysPaused(true);
                break;
            case "resume":
                SetHotkeysPaused(false);
                break;
            case "toggle":
                SetHotkeysPaused(!_pausedByUser);
                break;
            default:
                return CommandResponse.Fail("Usage: micmute hotkeys pause|resume|toggle", UsageError);
        }
        return CommandResponse.Ok(HotkeysPaused ? "Hotkeys paused" : "Hotkeys active");
    }

    private CommandResponse ConfigCommand(CommandRequest request)
    {
        switch (request.Word(1)?.ToLowerInvariant())
        {
            case "open":
                Shell?.OpenConfigFile();
                return CommandResponse.Ok();
            case "path":
            case null:
                return CommandResponse.Ok(ConfigPath);
            default:
                return CommandResponse.Fail("Usage: micmute config path|open", UsageError);
        }
    }

    /// <summary>Path of config.json (for "micmute config path").</summary>
    public string? ConfigPath { get; set; }

    private static CommandResponse UiCommand(Action action)
    {
        action();
        return CommandResponse.Ok();
    }

    /// <summary>
    /// Resolves --mic selectors to controllers. Default: every microphone of the active profile.
    /// A selector naming a device that isn't in the profile gets a temporary controller.
    /// </summary>
    private (List<MicrophoneController> Controllers, CommandResponse? Error) ResolveMics(CommandRequest request)
    {
        var selectors = request.GetAll("mic");
        if (selectors.Count == 0)
        {
            return _controllers.Count > 0 ? ([.. _controllers], null) : ([], CommandResponse.Fail("The active profile has no microphones."));
        }

        var result = new List<MicrophoneController>();
        foreach (var raw in selectors)
        {
            var selector = raw.Trim();
            var matches = Match(selector);
            if (matches.Count == 0)
            {
                if (CreateTemporaryController(selector) is { } temp)
                {
                    matches = [temp];
                }
                else
                {
                    return ([], CommandResponse.Fail($"No microphone matches '{selector}'. Run 'micmute devices' to list devices.", 2));
                }
            }
            result.AddRange(matches.Where(m => !result.Contains(m)));
        }
        return (result, null);
    }

    private List<MicrophoneController> Match(string selector)
    {
        if (selector.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return [.. _controllers];
        }

        if (selector.Equals("default", StringComparison.OrdinalIgnoreCase))
        {
            return _controllers.Where(c => c.Config.Device.Kind == DeviceKind.Default).ToList();
        }

        if (int.TryParse(selector, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            return index >= 1 && index <= _controllers.Count ? [_controllers[index - 1]] : [];
        }

        if (selector.StartsWith("vm:", StringComparison.OrdinalIgnoreCase))
        {
            var parts = selector.Split(':');
            if (parts.Length == 3 && parts[1].Length > 0)
            {
                var name = $"{char.ToUpperInvariant(parts[1][0])}{parts[1][1..].ToLowerInvariant()}[{parts[2]}]";
                return _controllers.Where(c => c.Config.Device.Kind == DeviceKind.Voicemeeter && string.Equals(c.Config.Device.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return [];
        }
        if (selector.StartsWith("name~", StringComparison.OrdinalIgnoreCase))
        {
            var text = selector[5..];
            return _controllers.Where(c => c.FullName.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return _controllers.Where(c =>
            string.Equals(c.FullName, selector, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.Config.Device.Name, selector, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.Config.Device.Id, selector, StringComparison.Ordinal)
            || (c.Target is AudioDeviceTarget t && t.DeviceId == selector)).ToList();
    }

    private readonly Dictionary<string, MicrophoneController> _temporary = [];

    private MicrophoneController? CreateTemporaryController(string selector)
    {
        if (_temporary.TryGetValue(selector, out var existing))
        {
            return existing;
        }

        var devices = _platform.Audio.GetCaptureDevices();
        var text = selector.StartsWith("name~", StringComparison.OrdinalIgnoreCase) ? selector[5..] : selector;
        var device = devices.FirstOrDefault(d => d.Id == text) ?? DeviceMatcher.Find(devices, DeviceSelector.Named(text));
        if (device is null)
        {
            return null;
        }

        var config = new MicrophoneConfig { Device = DeviceSelector.Named(device.Name, device.Id), Mode = HotkeyMode.Toggle };
        var controller = new MicrophoneController(config, new AudioDeviceTarget(_platform.Audio, config.Device), new ControllerOptions { ReleaseDelayMs = config.ReleaseDelayMs }, _dispatcher);
        controller.Enable(muteOnStartup: false);
        _temporary[selector] = controller;
        _profileResources.Add(new DisposableAction(() =>
        {
            _temporary.Remove(selector);
            controller.Dispose();
        }));
        return controller;
    }
}