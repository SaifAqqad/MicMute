using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Key = MicMute.Core.Hotkeys.Key;

namespace MicMute.App.Controls;

/// <summary>
/// Forwards keys and mouse buttons pressed in MicMute's own windows to the hotkey being recorded, so
/// recording works even when the hotkey method can't see raw input (desktop shortcuts portal).
/// </summary>
internal static class RecordingInput
{
    /// <summary>
    /// The global listener often sees a key before the window does, so the Enter that ended a
    /// recording can still reach the window afterwards and press the focused Record button again.
    /// Key presses are ignored for this long after recording ends.
    /// </summary>
    private const int AfterRecordingMs = 400;

    private static long IgnoreKeysUntil;

    /// <summary>Set while a hotkey is being recorded.</summary>
    public static Action<Key, bool>? Handler { get; set; }

    public static void End()
    {
        Handler = null;
        IgnoreKeysUntil = Environment.TickCount64 + AfterRecordingMs;
    }

    /// <summary>Listens to <paramref name="window"/>, ahead of its focused controls.</summary>
    public static void Attach(Window window)
    {
        // Tunnel so recording sees keys before focused controls do.
        window.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.KeyUpEvent, OnKey, RoutingStrategies.Tunnel);
        window.AddHandler(InputElement.PointerPressedEvent, OnPointer, RoutingStrategies.Tunnel);
    }

    private static void OnKey(object? sender, KeyEventArgs e)
    {
        if (Handler is not { } handler)
        {
            if (Environment.TickCount64 < IgnoreKeysUntil)
            {
                e.Handled = true;
            }

            return;
        }

        // Avalonia's PhysicalKey names follow the same W3C codes as MicMute's Key enum.
        if (Enum.TryParse<Key>(e.PhysicalKey.ToString(), out var key) && key != Key.Unknown)
        {
            handler(key, e.RoutedEvent == InputElement.KeyDownEvent);
        }

        e.Handled = true;
    }

    private static void OnPointer(object? sender, PointerPressedEventArgs e)
    {
        if (Handler is not { } handler)
        {
            return;
        }

        var properties = e.GetCurrentPoint(null).Properties;
        if (properties.IsXButton1Pressed)
        {
            handler(Key.MouseX1, true);
        }
        else if (properties.IsXButton2Pressed)
        {
            handler(Key.MouseX2, true);
        }
        else if (properties.IsMiddleButtonPressed)
        {
            handler(Key.MouseMiddle, true);
        }
    }
}