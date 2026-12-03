namespace MicMute.Core.Hotkeys;

/// <summary>One callback registered with the <see cref="HotkeyEngine"/>; dispose it to unregister.</summary>
internal sealed class HotkeyRegistration(HotkeyEngine engine, HotkeyCallback callback) : IDisposable
{
    public HotkeyCallback Callback { get; } = callback;

    public HotkeyGroup? Group { get; set; }

    public void Dispose() => engine.Unregister(this);
}
