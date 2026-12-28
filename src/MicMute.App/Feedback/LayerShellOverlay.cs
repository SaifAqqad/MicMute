using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using MicMute.Core.Config;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Platform.Shell;
using MicMute.Platform.Linux.Wayland;
using System.Runtime.Versioning;

namespace MicMute.App.Feedback;

/// <summary>
/// <see cref="IOverlayService"/> for Wayland compositors with the layer shell (KDE Plasma, niri, Hyprland,
/// Sway, COSMIC, ...): <see cref="OverlayView"/> rendered to a bitmap on a <see cref="WaylandOverlaySurface"/>.
/// Safe to call from any thread; the state lives on the UI thread.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LayerShellOverlay : IOverlayService
{
    private readonly WaylandOverlaySurface _surface;
    private OverlayView? _view;
    private OverlayConfig? _config;
    private MicState _state;
    private bool _active;
    private bool _locked = true;
    private bool _userHidden;
    private int? _countdown;
    private string? _muteIcon;
    private string? _unmuteIcon;

    public LayerShellOverlay(WaylandOverlaySurface surface)
    {
        _surface = surface;
        _surface.ScaleChanged += () => Dispatcher.UIThread.Post(Render);
        _surface.Moved += (position, display) => Dispatcher.UIThread.Post(() => OnMoved(position, display));
    }

    public bool IsSupported => true;

    public string? UnsupportedReason => null;

    public string? Limitation => null;

    /// <summary>Off, it goes in the layer below fullscreen windows, so a game can go straight to the display.</summary>
    public bool OverFullscreenIsOptional => true;

    public event Action? PositionsChanged;

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon) => Dispatcher.UIThread.Post(() =>
    {
        _config = config;
        _state = state;
        _muteIcon = customMuteIcon;
        _unmuteIcon = customUnmuteIcon;
        _userHidden = false;
        _countdown = null;
        Render();
    });

    public void Hide() => Dispatcher.UIThread.Post(() =>
    {
        _config = null;
        _surface.Update(null);
    });

    public void SetState(MicState state) => Dispatcher.UIThread.Post(() =>
    {
        _state = state;
        Render();
    });

    public void SetActivity(bool active) => Dispatcher.UIThread.Post(() =>
    {
        if (_active != active)
        {
            _active = active;
            Render(restyle: false);
        }
    });

    public void SetCountdown(int? seconds) => Dispatcher.UIThread.Post(() =>
    {
        var restyle = (_countdown is null) != (seconds is null);
        _countdown = seconds;
        Render(restyle);
    });

    public void ToggleVisible() => Dispatcher.UIThread.Post(() =>
    {
        _userHidden = !_userHidden;
        Render();
    });

    public void ToggleLock() => Dispatcher.UIThread.Post(() =>
    {
        _locked = !_locked;
        _userHidden = false;
        Render();
    });

    /// <summary>The compositor keeps the overlay layer above every window.</summary>
    public void BringToFront()
    {
    }

    private void Render() => Render(restyle: true);

    /// <param name="restyle">False when only the activity dot or the countdown changed: that happens many times a second.</param>
    private void Render(bool restyle)
    {
        if (_config is not { } config || !OverlayView.IsShown(config, _state, _locked, _userHidden, _countdown is not null))
        {
            _surface.Update(null);
            return;
        }

        if (_view is null || restyle)
        {
            _view ??= new OverlayView();
            _view.Apply(config, _state, _locked, _muteIcon, _unmuteIcon);
        }

        _view.SetActivity(_active && _state == MicState.Online && config.ActivityIndicator.Enabled);
        _view.SetCountdown(_countdown);
        _view.Measure(Size.Infinity);
        var size = _view.DesiredSize;
        _view.Arrange(new Rect(size));

        var width = (int)Math.Ceiling(size.Width);
        var height = (int)Math.Ceiling(size.Height);
        var scale = _surface.Scale;
        var pixelSize = new PixelSize((int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale));
        using var bitmap = new RenderTargetBitmap(pixelSize, new Vector(96 * scale, 96 * scale));
        bitmap.Render(_view);
        var stride = pixelSize.Width * 4;
        var pixels = new byte[stride * pixelSize.Height];
        unsafe
        {
            fixed (byte* p = pixels)
            {
                bitmap.CopyPixels(new PixelRect(pixelSize), (nint)p, pixels.Length, stride);
            }
        }

        if (bitmap.Format == PixelFormats.Rgba8888)
        {
            SwapRedBlue(pixels);
        }

        _surface.Update(new WaylandOverlayFrame
        {
            Pixels = pixels,
            PixelWidth = pixelSize.Width,
            PixelHeight = pixelSize.Height,
            Width = width,
            Height = height,
            Scale = scale,
            ClickThrough = _locked,
            OverFullscreen = config.OverFullscreen,
            Positions = [.. config.Positions.Select(p => new ScreenPosition { DisplayId = p.DisplayId, X = p.X, Y = p.Y })],
        });
    }

    private static void SwapRedBlue(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }
    }

    private void OnMoved(ScreenPosition position, DisplayIdentity? display)
    {
        if (_config is null)
        {
            return;
        }

        _config.Positions.RemoveAll(p => p.DisplayId is null || display?.Replaces(p.DisplayId) == true);
        _config.Positions.Insert(0, position);
        PositionsChanged?.Invoke();
        Render(); // tells the surface the drop is saved
    }

    public void Dispose() => _surface.Dispose();
}