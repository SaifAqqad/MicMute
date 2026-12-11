using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Core.Platform.Audio;
using MicMute.Core.Platform.Feedback;
using MicMute.Platform.Linux.DBus;
using RentADeveloper.ResXLocalization;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Gnome;

/// <summary>Overlay rendered by the GNOME Shell extension (GNOME Wayland has no other always-on-top surface).</summary>
public sealed class GnomeExtensionOverlay : IOverlayService
{
    private OverlayConfig? _config;
    private MicState _state;
    private bool _active;
    private bool _visible;
    private bool _locked = true;
    private int? _countdown;
    private string? _muteIcon;
    private string? _unmuteIcon;

    public GnomeExtensionOverlay()
    {
        GnomeShellExtension.OverlayMoved += OnMoved;
        GnomeShellExtension.AvailabilityChanged += Push;
    }

    public bool IsSupported => GnomeShellExtension.IsAvailable;

    public string? UnsupportedReason => IsSupported ? null : Localizer.Current.Get(StringsKeys.overlay_gnomeNeedsExtension);

    public string? Limitation => null;

    /// <summary>
    /// The extension keeps GNOME from handing a fullscreen game straight to the display while the
    /// overlay is up (or the overlay wouldn't be drawn), which costs the game some performance.
    /// </summary>
    public bool OverFullscreenIsOptional => true;

    public event Action? PositionsChanged;

    public void Show(OverlayConfig config, MicState state, string? customMuteIcon, string? customUnmuteIcon)
    {
        _config = config;
        _state = state;
        _muteIcon = customMuteIcon;
        _unmuteIcon = customUnmuteIcon;
        _visible = true;
        _countdown = null;
        Push();
    }

    public void Hide()
    {
        _visible = false;
        _config = null;
        if (_countdown is not null)
        {
            _countdown = null;
            GnomeShellExtension.SetOverlayCountdown(0);
        }

        GnomeShellExtension.SetOverlay("hidden", false, 0, false, 0, 0, true, null, null);
    }

    public void SetState(MicState state)
    {
        _state = state;
        Push();
    }

    public void SetActivity(bool active)
    {
        _active = active;
        Push();
    }

    public void SetCountdown(int? seconds)
    {
        var wasCounting = _countdown is not null;
        _countdown = seconds;
        if (wasCounting != seconds is not null)
        {
            Push(); // the countdown can show an overlay that's set to show only while muted
        }

        GnomeShellExtension.SetOverlayCountdown(seconds ?? 0);
    }

    public void ToggleVisible()
    {
        if (_config is null)
        {
            return;
        }

        _visible = !_visible;
        Push();
    }

    public void ToggleLock()
    {
        _locked = !_locked;
        _visible = true;
        Push();
    }

    /// <summary>The shell draws the overlay above every window already.</summary>
    public void BringToFront()
    {
    }

    private void Push()
    {
        if (_config is not { } config)
        {
            return;
        }

        var shown = _visible && (_countdown is not null || !_locked || config.ShowWhen == OverlayShowWhen.Always
            || (config.ShowWhen == OverlayShowWhen.Muted) == (_state == MicState.Muted));
        var position = config.Positions.FirstOrDefault() ?? new ScreenPosition { X = 0.96, Y = 0.05 };
        GnomeShellExtension.SetOverlayOverFullscreen(config.OverFullscreen);
        GnomeShellExtension.SetOverlay(
            shown ? (_state == MicState.Muted ? "muted" : "unmuted") : "hidden",
            _active && config.ActivityIndicator.Enabled && _state == MicState.Online,
            config.Size, config.Theme == OverlayTheme.Light, position.X, position.Y, _locked, _muteIcon, _unmuteIcon);
    }

    private void OnMoved(double x, double y)
    {
        if (_config is null)
        {
            return;
        }

        var first = _config.Positions.FirstOrDefault(p => p.DisplayId is null or "gnome-primary");
        if (first is null)
        {
            first = new ScreenPosition { DisplayId = "gnome-primary" };
            _config.Positions.Insert(0, first);
        }
        first.X = x;
        first.Y = y;
        PositionsChanged?.Invoke();
    }

    public void Dispose()
    {
        GnomeShellExtension.OverlayMoved -= OnMoved;
        GnomeShellExtension.AvailabilityChanged -= Push;
    }
}