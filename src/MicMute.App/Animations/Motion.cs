using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;

namespace MicMute.App.Animations;

/// <summary>The settings window's shared motion: content fades in while rising a few pixels.</summary>
internal static class Motion
{
    public static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(240);

    private static readonly Animation Enter = new()
    {
        Duration = EnterDuration,
        Easing = new CubicEaseOut(),
        FillMode = FillMode.Forward,
        Children =
        {
            new KeyFrame
            {
                Cue = new Cue(0),
                Setters =
                {
                    new Setter(Visual.OpacityProperty, 0d),
                    new Setter(TranslateTransform.YProperty, 12d),
                },
            },
            new KeyFrame
            {
                Cue = new Cue(1),
                Setters =
                {
                    new Setter(Visual.OpacityProperty, 1d),
                    new Setter(TranslateTransform.YProperty, 0d),
                },
            },
        },
    };

    /// <summary>Plays the entrance animation on a page or tab that just became visible.</summary>
    public static Task EnterAsync(Visual visual, CancellationToken cancellationToken = default) =>
        Enter.RunAsync(visual, cancellationToken);
}