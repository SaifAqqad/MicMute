using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;
using RentADeveloper.ResXLocalization;

namespace MicMute.Platform.Linux;

/// <summary>"None": hotkeys come only from CLI/DBus commands bound in the desktop's own settings.</summary>
public sealed class NullInputBackend : IInputBackend
{
    public string Name => Localizer.Current.Get(StringsKeys.input_none);

    public InputCapabilities Capabilities => InputCapabilities.None;

    public InputBackendStatus Status => InputBackendStatus.Running;

    public string? StatusMessage => Localizer.Current.Get(StringsKeys.input_none_status);

    public event Action? StatusChanged
    {
        add { }
        remove { }
    }

    public void Start(Core.Hotkeys.HotkeyEngine engine)
    {
    }

    public void Stop()
    {
    }

    public void Dispose()
    {
    }
}