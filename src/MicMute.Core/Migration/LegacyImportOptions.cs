using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Migration;

/// <summary>Platform hooks that make the migration more precise on the OS the v1 config came from (Windows).</summary>
public sealed class LegacyImportOptions
{
    /// <summary>Layout-aware VK → key translation (Windows: MapVirtualKeyEx with the current layout).</summary>
    public AhkHotkeyParser.VirtualKeyMapper? VirtualKeyMapper { get; init; }

    /// <summary>Maps a v1 overlay DisplayId ("DeviceString_Serial") to the v2 display ID, or null if unknown.</summary>
    public Func<string, string?>? DisplayIdMapper { get; init; }

    /// <summary>Converts absolute desktop pixels to a display-relative position, or null if no display contains it.</summary>
    public Func<int, int, ScreenPosition?>? AbsolutePositionConverter { get; init; }

    /// <summary>Where custom sounds/icons found next to the old config are copied to (null = don't copy).</summary>
    public string? AssetDestinationDirectory { get; init; }
}
