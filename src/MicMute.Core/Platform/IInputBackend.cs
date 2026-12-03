using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform;

/// <summary>Delivers keyboard/mouse input to the <see cref="HotkeyEngine"/>.</summary>
public interface IInputBackend : IDisposable
{
    string Name { get; }

    InputCapabilities Capabilities { get; }

    InputBackendStatus Status { get; }

    string? StatusMessage { get; }

    event Action? StatusChanged;

    /// <summary>Starts feeding <paramref name="engine"/>. Desktop-bound backends read its registrations.</summary>
    void Start(HotkeyEngine engine);

    void Stop();

    /// <summary>Why a hotkey can't work with this backend, or null if it can.</summary>
    string? ExplainUnsupported(HotkeyDefinition hotkey)
    {
        if (hotkey.IsModifierOnly && !Capabilities.HasFlag(InputCapabilities.ModifierOnly))
        {
            return "Single-modifier hotkeys aren't supported by this hotkey method.";
        }

        if (hotkey.Keys.Any(KeyInfo.IsMouseButton) && !Capabilities.HasFlag(InputCapabilities.MouseButtons))
        {
            return "Mouse-button hotkeys aren't supported by this hotkey method.";
        }

        if (!hotkey.Passthrough && !Capabilities.HasFlag(InputCapabilities.Suppression) && !Capabilities.HasFlag(InputCapabilities.DesktopBound))
        {
            return "Blocking hotkeys (passthrough off) need extra access with this hotkey method; it will act as passthrough.";
        }

        return null;
    }
}

// ------------------------------------------------------------------ Tray / menu bar