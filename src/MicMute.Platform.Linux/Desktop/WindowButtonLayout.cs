using MicMute.Core.Diagnostics;
using MicMute.Platform.Linux.DBus;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Desktop;

/// <summary>
/// Which title bar buttons GNOME shows and on which side, from
/// <c>org.gnome.desktop.wm.preferences button-layout</c> (for example
/// <c>"appmenu:minimize,maximize,close"</c>), so a drawn title bar matches the other windows.
/// </summary>
public sealed record WindowButtonLayout(IReadOnlyList<WindowButton> Left, IReadOnlyList<WindowButton> Right)
{
    /// <summary>GNOME's default: a close button on the right.</summary>
    public static WindowButtonLayout Default { get; } = new([], [WindowButton.Close]);

    /// <summary>The layout read at startup, or <see cref="Default"/>.</summary>
    public static WindowButtonLayout Current { get; private set; } = Default;

    /// <summary>Reads the layout through the Settings portal, which also works inside a sandbox.</summary>
    public static async Task LoadAsync()
    {
        try
        {
            var value = await Bus.CallAsync("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings", "ReadOne", "ss",
                (ref MessageWriter w) =>
                {
                    w.WriteString("org.gnome.desktop.wm.preferences");
                    w.WriteString("button-layout");
                }, m => m.GetBodyReader().ReadVariantValue()).ConfigureAwait(false);
            while (value.Type == VariantValueType.Variant)
            {
                value = value.GetVariantValue();
            }

            if (value.Type == VariantValueType.String)
            {
                Current = Parse(value.GetString());
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Desktop", $"Couldn't read the window button layout: {ex.Message}");
        }
    }

    /// <summary>Parses a <c>button-layout</c> value, ignoring items that aren't buttons (appmenu, icon, spacer).</summary>
    public static WindowButtonLayout Parse(string? layout)
    {
        if (string.IsNullOrWhiteSpace(layout))
        {
            return Default;
        }

        var sides = layout.Split(':', 2);
        return new WindowButtonLayout(ParseSide(sides[0]), sides.Length > 1 ? ParseSide(sides[1]) : []);
    }

    private static WindowButton[] ParseSide(string side)
    {
        var buttons = new List<WindowButton>();
        foreach (var item in side.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            WindowButton? button = item switch
            {
                "minimize" => WindowButton.Minimize,
                "maximize" => WindowButton.Maximize,
                "close" => WindowButton.Close,
                _ => null,
            };
            if (button is { } b && !buttons.Contains(b))
            {
                buttons.Add(b);
            }
        }

        return [.. buttons];
    }
}