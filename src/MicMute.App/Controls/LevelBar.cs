using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MicMute.App.ViewModels;
using System.ComponentModel;

namespace MicMute.App.Controls;

/// <summary>
/// The live microphone level under a threshold slider: it fills to the level, green once it reaches
/// the threshold (it would count) and grey below it, with a tick at the threshold. It holds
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

    /// <summary>The level drawn: it follows a rise at once and falls back gently, so speech doesn't flicker.</summary>
    private double _shown;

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
            _held.PropertyChanged -= OnMonitorChanged;
            _hold?.Dispose();
            _hold = null;
        }

        _held = wanted;
        _shown = 0;
        if (wanted is not null)
        {
            wanted.PropertyChanged += OnMonitorChanged;
            _hold = wanted.Acquire();
        }

        InvalidateVisual();
    }

    private void OnMonitorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MicLevelMonitor.Level) && _held is { } monitor)
        {
            _shown = Math.Max(monitor.Level, _shown - 4);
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
        if (_shown > 0)
        {
            var fill = new Rect(Inset, top, width * Math.Clamp(_shown, 0, 100) / 100, BarHeight);
            context.DrawRectangle(_shown >= Threshold ? HeardBrush : QuietBrush, null, new RoundedRect(fill, BarHeight / 2));
        }

        var tick = Inset + (width * Math.Clamp(Threshold, 0, 100) / 100);
        context.DrawRectangle(TickBrush, null, new Rect(tick - 1, 0, 2, TickHeight));
    }
}