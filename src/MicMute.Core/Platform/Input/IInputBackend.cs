using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;

namespace MicMute.Core.Platform.Input;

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
        if (hotkey.IsGamepad)
        {
            return null; // read by IGamepadService, not by this backend
        }

        if (hotkey.IsModifierOnly && !Capabilities.HasFlag(InputCapabilities.ModifierOnly))
        {
            return Localizer.Current.Get(StringsKeys.hotkey_unsupported_modifierOnly);
        }

        if (hotkey.Keys.Any(KeyInfo.IsMouseButton) && !Capabilities.HasFlag(InputCapabilities.MouseButtons))
        {
            return Localizer.Current.Get(StringsKeys.hotkey_unsupported_mouse);
        }

        if (!hotkey.Passthrough && !Capabilities.HasFlag(InputCapabilities.Suppression) && !Capabilities.HasFlag(InputCapabilities.DesktopBound))
        {
            return Localizer.Current.Get(StringsKeys.hotkey_unsupported_blocking);
        }

        return null;
    }
}

// ------------------------------------------------------------------ Tray / menu bar