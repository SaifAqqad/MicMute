using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeGamepads : IGamepadService
{
    private readonly List<GamepadState> _pads = [];
    private HotkeyEngine? _engine;

    public IReadOnlyList<GamepadInfo> Connected => [.. _pads.Select(p => p.Info)];

    public bool IsRunning => _engine is not null;

    public event Action? DevicesChanged;

    public void Start(HotkeyEngine engine) => _engine = engine;

    public void Stop()
    {
        _engine = null;
        _pads.Clear();
    }

    public GamepadState Connect(string name, string? id, GamepadLayout layout = GamepadLayout.Generic)
    {
        var state = new GamepadState(new GamepadInfo(_pads.Count + 1, name, id, layout), _engine!);
        _pads.Add(state);
        DevicesChanged?.Invoke();
        return state;
    }

    public void Disconnect(GamepadState pad)
    {
        _pads.Remove(pad);
        pad.Disconnect();
        DevicesChanged?.Invoke();
    }

    public void Dispose() => Stop();
}