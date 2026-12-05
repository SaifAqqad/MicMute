using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Input;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeInput : IInputBackend
{
    public HotkeyEngine? Engine { get; private set; }

    public string Name => "Fake";

    public InputCapabilities Capabilities => InputCapabilities.All;

    public InputBackendStatus Status => InputBackendStatus.Running;

    public string? StatusMessage => null;

    public event Action? StatusChanged;

    public void Start(HotkeyEngine engine) => Engine = engine;

    public void Stop() => Engine = null;

    public void Press(params Key[] keys)
    {
        foreach (var key in keys)
        {
            Engine!.Process(new InputEvent(key, true));
        }

        foreach (var key in keys.Reverse())
        {
            Engine!.Process(new InputEvent(key, false));
        }
    }

    public void Down(Key key) => Engine!.Process(new InputEvent(key, true));

    public void Up(Key key) => Engine!.Process(new InputEvent(key, false));

    public void Dispose() => StatusChanged?.Invoke();
}