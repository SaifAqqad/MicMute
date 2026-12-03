using Avalonia;
using Avalonia.Animation;

namespace MicMute.App.Animations;

/// <summary>
/// Tab switch: the old content disappears at once (tabs differ in height, so cross-fading them
/// overlaps text) and the new one fades in.
/// </summary>
public sealed class FadeSlideTransition : IPageTransition
{
    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (from is not null)
        {
            from.IsVisible = false;
        }

        if (to is not null)
        {
            to.IsVisible = true;
            await Motion.TabInAsync(to, cancellationToken);
        }
    }
}