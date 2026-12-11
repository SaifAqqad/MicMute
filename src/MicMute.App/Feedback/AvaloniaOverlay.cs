using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;

namespace MicMute.App.Feedback;

/// <summary><see cref="IOverlayService"/> on top of <see cref="OverlayWindow"/>; safe to call from any thread.</summary>
/// <param name="limitation">Describes how the window falls short on this desktop, if it does.</param>
internal sealed class AvaloniaOverlay(Func<string?>? limitation = null) : IOverlayService
{
    private OverlayWindow? _window;

    public bool IsSupported => true;

    public string? UnsupportedReason => null;

    public string? Limitation => limitation?.Invoke();

    public bool OverFullscreenIsOptional => false;

    public event Action? PositionsChanged;

    private OverlayWindow Window
    {
        get
        {
            if (_window is null)
            {
                _window = new OverlayWindow();
                _window.PositionsChanged += () => PositionsChanged?.Invoke();
            }
            return _window;
        }
    }

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon) =>
        Dispatcher.UIThread.Post(() => Window.Configure(config, state, customMuteIcon, customUnmuteIcon));

    public void Hide() => Dispatcher.UIThread.Post(() => _window?.Remove());

    public void SetState(MicState state) => Dispatcher.UIThread.Post(() => _window?.SetState(state));

    public void SetActivity(bool active) => Dispatcher.UIThread.Post(() => _window?.SetActivity(active));

    public void SetCountdown(int? seconds) => Dispatcher.UIThread.Post(() => _window?.SetCountdown(seconds));

    public void ToggleVisible() => Dispatcher.UIThread.Post(() => _window?.ToggleVisible());

    public void ToggleLock() => Dispatcher.UIThread.Post(() => _window?.ToggleLock());

    public void BringToFront()
    {
        if (!OperatingSystem.IsWindows())
        {
            return; // macOS and X11 keep it above fullscreen apps by window level / override-redirect
        }

        Dispatcher.UIThread.Post(Raise);
        // Some games make themselves topmost a moment after they activate, landing above us again.
        DispatcherTimer.RunOnce(Raise, TimeSpan.FromMilliseconds(750));
    }

    private void Raise()
    {
        if (_window is { IsVisible: true } window)
        {
            WindowTweaks.RaiseTopmost(window);
        }
    }

    public void Dispose() => Dispatcher.UIThread.Post(() => _window?.Close());
}