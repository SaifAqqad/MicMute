namespace MicMute.Core.Hotkeys;

/// <summary>Callback for a registered hotkey. Runs on the engine's dispatcher, never on the hook thread.</summary>
public delegate void HotkeyCallback(HotkeyEventKind kind, long timestampMs);
