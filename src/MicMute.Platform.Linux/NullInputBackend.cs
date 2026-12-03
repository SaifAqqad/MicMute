using MicMute.Core.Commands;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;
using MicMute.Platform.Linux.Audio;
using MicMute.Platform.Linux.DBus;
using MicMute.Platform.Linux.Desktop;
using MicMute.Platform.Linux.Input;

namespace MicMute.Platform.Linux;

/// <summary>"None": hotkeys come only from CLI/DBus commands bound in the desktop's own settings.</summary>
public sealed class NullInputBackend : IInputBackend
{
    public string Name => "Commands only";

    public InputCapabilities Capabilities => InputCapabilities.None;

    public InputBackendStatus Status => InputBackendStatus.Running;

    public string? StatusMessage => "MicMute isn't listening for keys; bind `micmute` commands in your desktop's keyboard settings.";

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
