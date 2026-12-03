namespace MicMute.Core.Hotkeys;

/// <summary>Registrations that share one hotkey definition (v1: one hotkey, several microphones).</summary>
internal sealed class HotkeyGroup(HotkeyDefinition definition, int order)
{
    public HotkeyDefinition Definition { get; } = definition;

    public int Order { get; } = order;

    public List<HotkeyRegistration> Bindings { get; } = [];
}
