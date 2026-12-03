using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;

namespace MicMute.App.Animations;

/// <summary>
/// The settings window's motion. Kept short and small on purpose: content fades in and drifts a
/// few pixels at most, so switching pages feels smooth rather than busy.
/// </summary>
internal static class Motion
{
    /// <summary>A page: fades in while settling 4 px.</summary>
    private static readonly Animation Page = Create(TimeSpan.FromMilliseconds(180), 4);

    /// <summary>A tab inside a page: fades in only.</summary>
    private static readonly Animation Tab = Create(TimeSpan.FromMilliseconds(140), 0);

    public static Task PageInAsync(Visual visual, CancellationToken cancellationToken = default) =>
        Page.RunAsync(visual, cancellationToken);

    public static Task TabInAsync(Visual visual, CancellationToken cancellationToken = default) =>
        Tab.RunAsync(visual, cancellationToken);

    private static Animation Create(TimeSpan duration, double rise)
    {
        var from = new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0d) } };
        var to = new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1d) } };
        if (rise > 0)
        {
            from.Setters.Add(new Setter(TranslateTransform.YProperty, rise));
            to.Setters.Add(new Setter(TranslateTransform.YProperty, 0d));
        }

        return new Animation
        {
            Duration = duration,
            Easing = new QuadraticEaseOut(),
            FillMode = FillMode.Forward,
            Children = { from, to },
        };
    }
}