using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Config;

/// <summary>
/// Ties positions saved by older versions, which only know a display's model, to the displays themselves
/// while it's still clear which ones they fit.
/// </summary>
public static class ScreenPositionUpgrade
{
    /// <summary>Upgrades every profile; false if there was nothing to change.</summary>
    public static bool Apply(AppConfig config, IReadOnlyList<DisplayIdentity> displays)
    {
        var changed = false;
        foreach (var profile in config.Profiles)
        {
            changed |= UpgradeOverlay(profile.Overlay, displays);
            changed |= UpgradeOsd(profile.Osd, displays);
        }

        return changed;
    }

    /// <summary>
    /// Displays of the same model each get a copy: the old position can't tell which one it was for. The
    /// first copy is for the display the older version would have used.
    /// </summary>
    private static bool UpgradeOverlay(OverlayConfig overlay, IReadOnlyList<DisplayIdentity> displays)
    {
        var taken = overlay.Positions.Select(p => p.DisplayId).ToList();
        var upgraded = new List<ScreenPosition>();
        var changed = false;
        foreach (var saved in overlay.Positions)
        {
            var matches = saved.DisplayId is { } id ? DisplayIdentity.FindOutdated(id, taken, displays) : [];
            if (matches.Count == 0)
            {
                upgraded.Add(saved);
                continue;
            }

            upgraded.AddRange(matches.Select(d => new ScreenPosition { DisplayId = d.Id, X = saved.X, Y = saved.Y }));
            taken.AddRange(matches.Select(d => d.Id));
            changed = true;
        }

        if (changed)
        {
            overlay.Positions = upgraded; // replaced, not edited: the overlay may be reading the old list
        }

        return changed;
    }

    /// <summary>With several displays of the model it stays on the primary one, where older versions always showed it.</summary>
    private static bool UpgradeOsd(OsdConfig osd, IReadOnlyList<DisplayIdentity> displays)
    {
        if (osd.Position is not { DisplayId: { } id } saved)
        {
            return false;
        }

        var matches = DisplayIdentity.FindOutdated(id, [id], displays);
        if (matches.Count == 0)
        {
            return false;
        }

        osd.Position = new ScreenPosition { DisplayId = matches.Count == 1 ? matches[0].Id : null, X = saved.X, Y = saved.Y };
        return true;
    }
}