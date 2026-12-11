using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MicMute.App.ViewModels;

namespace MicMute.App.Controls;

/// <summary>
/// The live microphone level under a threshold slider, with a tick at the threshold. It fills to the
/// level as measured, without smoothing, and is green exactly while the setting would count it as
/// sound: at or over the threshold, and for <see cref="HoldMs"/> after, like the activity dot. It holds
/// <see cref="Monitor"/> only while <see cref="IsActive"/> and in a window, so the microphone is
/// metered only while the bar can be seen.
/// </summary>
internal sealed class LevelBar : Control
{
    public static readonly StyledProperty<MicLevelMonitor?> MonitorProperty =
        AvaloniaProperty.Register<LevelBar, MicLevelMonitor?>(nameof(Monitor));

    public static readonly StyledProperty<double> ThresholdProperty =
        AvaloniaProperty.Register<LevelBar, double>(nameof(Threshold));

    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<LevelBar, bool>(nameof(IsActive));

    public static readonly StyledProperty<int> HoldMsProperty =
        AvaloniaProperty.Register<LevelBar, int>(nameof(HoldMs));

    /// <summary>Half the slider thumb's width: the slider's 0 and 100 sit this far in from its edges.</summary>
    private const double Inset = 10;

    private const double BarHeight = 4;
    private const double TickHeight = 10;

    private static readonly IBrush TrackBrush = new SolidColorBrush(Color.Parse("#40808080"));
    private static readonly IBrush QuietBrush = new SolidColorBrush(Color.Parse("#A08A8A93"));
    private static readonly IBrush HeardBrush = new SolidColorBrush(Color.Parse("#30A46C"));
    private static readonly IBrush TickBrush = new SolidColorBrush(Color.Parse("#C0808080"));

    private MicLevelMonitor? _held;
    private bool _attached;
    private IDisposable? _hold;

    private int _level;
    private long _aboveMs = long.MinValue;
    private bool _heard;

    static LevelBar()
    {
        AffectsRender<LevelBar>(ThresholdProperty);
    }

    public MicLevelMonitor? Monitor
    {
        get => GetValue(MonitorProperty);
        set => SetValue(MonitorProperty, value);
    }

    /// <summary>The threshold, 0-100, as on the slider above.</summary>
    public double Threshold
    {
        get => GetValue(ThresholdProperty);
        set => SetValue(ThresholdProperty, value);
    }

    /// <summary>How long the setting keeps counting sound after the level drops below the threshold.</summary>
    public int HoldMs
    {
        get => GetValue(HoldMsProperty);
        set => SetValue(HoldMsProperty, value);
    }

    /// <summary>The threshold is in use, so the level is worth listening to.</summary>
    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width, TickHeight);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        UpdateHold();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _attached = false;
        UpdateHold();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MonitorProperty || change.Property == IsActiveProperty)
        {
            UpdateHold();
        }
        else if (change.Property == ThresholdProperty)
        {
            _aboveMs = long.MinValue; // the hold belonged to the old threshold
            Update(_level);
        }
    }

    private void UpdateHold()
    {
        var wanted = IsActive && _attached ? Monitor : null;
        if (wanted == _held)
        {
            return;
        }

        if (_held is not null)
        {
            _held.Sampled -= OnSampled;
            _hold?.Dispose();
            _hold = null;
        }

        _held = wanted;
        _level = 0;
        _heard = false;
        _aboveMs = long.MinValue;
        if (wanted is not null)
        {
            wanted.Sampled += OnSampled;
            _hold = wanted.Acquire();
        }

        InvalidateVisual();
    }

    private void OnSampled()
    {
        if (_held is { } monitor)
        {
            Update(monitor.Level);
        }
    }

    /// <summary>Redraws only when what's drawn changes: most readings of a quiet room are equal.</summary>
    private void Update(int level)
    {
        var now = Environment.TickCount64;
        if (level >= Threshold)
        {
            _aboveMs = now;
        }

        var heard = level >= Threshold || now - _aboveMs < HoldMs;
        if (level != _level || heard != _heard)
        {
            _level = level;
            _heard = heard;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        var width = Bounds.Width - (2 * Inset);
        if (width <= 0)
        {
            return;
        }

        var top = (TickHeight - BarHeight) / 2;
        context.DrawRectangle(TrackBrush, null, new RoundedRect(new Rect(Inset, top, width, BarHeight), BarHeight / 2));
        if (_level > 0)
        {
            var fill = new Rect(Inset, top, width * Math.Clamp(_level, 0, 100) / 100, BarHeight);
            context.DrawRectangle(_heard ? HeardBrush : QuietBrush, null, new RoundedRect(fill, BarHeight / 2));
        }

        var tick = Inset + (width * Math.Clamp(Threshold, 0, 100) / 100);
        context.DrawRectangle(TickBrush, null, new Rect(tick - 1, 0, 2, TickHeight));
    }
}