using Avalonia.Threading;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Input;
using RentADeveloper.ResXLocalization;

namespace MicMute.App.Settings;

/// <summary>Game controllers for the settings: connected ones, their buttons, and recording them.</summary>
internal sealed partial class SettingsHost
{
    private readonly Dictionary<Action, Action> _gamepadHandlers = [];

    public GamepadLayout RecordedGamepadLayout { get; private set; } = GamepadLayout.Generic;

    public bool SupportsGamepads => host.Services.Gamepads is not null;

    public IReadOnlyList<GamepadInfo> GetGamepads() =>
        host.Services.Gamepads is { IsRunning: true } gamepads ? gamepads.Connected : [];

    public event Action? GamepadsChanged
    {
        add
        {
            if (value is null || host.Services.Gamepads is not { } gamepads)
            {
                return;
            }

            void OnUiThread() => Dispatcher.UIThread.Post(value);
            _gamepadHandlers[value] = OnUiThread;
            gamepads.DevicesChanged += OnUiThread;
        }
        remove
        {
            if (value is not null && host.Services.Gamepads is { } gamepads && _gamepadHandlers.Remove(value, out var handler))
            {
                gamepads.DevicesChanged -= handler;
            }
        }
    }

    public IDisposable WatchGamepadButtons(Action<int, Key, bool> onButton)
    {
        void OnRaw(InputEvent e)
        {
            if (KeyInfo.IsGamepad(e.Key))
            {
                Dispatcher.UIThread.Post(() => onButton(e.Device, e.Key, e.IsDown));
            }
        }

        host.Engine.RawInput += OnRaw;
        return new RecordingSubscription(() => host.Engine.RawInput -= OnRaw);
    }

    /// <summary>Notes which kind of controller a recorded button came from.</summary>
    private void NoteRecordedGamepad(in InputEvent e)
    {
        if (KeyInfo.IsGamepad(e.Key) && e.IsDown)
        {
            var device = e.Device;
            RecordedGamepadLayout = GetGamepads().FirstOrDefault(g => g.Id == device)?.Layout ?? GamepadLayout.Generic;
        }
    }

    /// <summary>Why a controller hotkey won't work now, or null.</summary>
    private string? ExplainGamepadUnsupported() =>
        host.Services.Gamepads is null ? Localizer.Current.Get(StringsKeys.gamepads_unsupported)
        : !host.Service.Config.Hotkeys.Gamepads ? Localizer.Current.Get(StringsKeys.gamepads_turnedOff)
        : null;
}