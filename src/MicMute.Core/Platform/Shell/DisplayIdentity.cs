namespace MicMute.Core.Platform.Shell;

/// <summary>What tells a connected display apart from the others, including others of the same model.</summary>
/// <param name="Id">
/// The ID positions are saved under: <c>edid:MFG-PRODUCT-SERIAL@PORT</c>, without the serial when the
/// display has none. A display that can't be identified goes by its name.
/// </param>
/// <param name="Name">What 2.0.x saved positions under: the model name, or on Linux the connector.</param>
/// <param name="LegacyId">1.x's ID, if the platform had one.</param>
public sealed record DisplayIdentity(string Id, string? Name = null, string? LegacyId = null)
{
    internal const string EdidPrefix = "edid:";

    /// <summary>Separates the monitor's own part of the ID from the port it's connected to.</summary>
    public const char PortSeparator = '@';

    /// <summary>
    /// The display a position was saved for, or null when it isn't connected. An exact match always
    /// wins. After that the same monitor on another port, then IDs saved by older versions; those can
    /// fit several displays, so they never take one that another saved position names exactly.
    /// </summary>
    /// <param name="savedId">The saved position's display ID.</param>
    /// <param name="allSavedIds">The IDs of every saved position, <paramref name="savedId"/> included.</param>
    public static DisplayIdentity? Find(string savedId, IEnumerable<string?> allSavedIds, IReadOnlyList<DisplayIdentity> displays)
    {
        if (displays.FirstOrDefault(d => d.IsExactly(savedId)) is { } exact)
        {
            return exact;
        }

        var free = Free(allSavedIds, displays);
        return SameMonitor(savedId, free).FirstOrDefault()
            // 1.x's "NAME_SERIAL" for a display whose name has changed since.
            ?? free.Find(d => !IsEdid(savedId) && savedId.Contains('_') && !string.IsNullOrEmpty(d.Name) && savedId.Contains(d.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The displays an ID saved by an older version stands for, which is every one of its model when it
    /// has nothing more to go by. Empty for current IDs and displays that aren't connected.
    /// </summary>
    public static IReadOnlyList<DisplayIdentity> FindOutdated(string savedId, IEnumerable<string?> allSavedIds, IReadOnlyList<DisplayIdentity> displays) =>
        WithoutPort(savedId) != savedId || displays.Any(d => d.IsExactly(savedId)) ? [] : SameMonitor(savedId, Free(allSavedIds, displays));

    /// <summary>
    /// Whether a new position for this display replaces the one saved under <paramref name="savedId"/>.
    /// The same monitor on another port doesn't count: without a serial it may be a second one.
    /// </summary>
    public bool Replaces(string? savedId) =>
        savedId is null || IsExactly(savedId) || Same(LegacyId, savedId) || Same(Name, savedId) || Same(WithoutPort(Id), savedId);

    private static List<DisplayIdentity> Free(IEnumerable<string?> allSavedIds, IReadOnlyList<DisplayIdentity> displays)
    {
        var saved = allSavedIds.ToList();
        return [.. displays.Where(d => !saved.Any(d.IsExactly))];
    }

    /// <summary>The displays that fit best: by 1.x's ID, then by model and serial, then by name.</summary>
    private static List<DisplayIdentity> SameMonitor(string savedId, List<DisplayIdentity> displays)
    {
        List<DisplayIdentity> matches = displays.FindAll(d => Same(d.LegacyId, savedId));
        if (matches.Count == 0 && IsEdid(savedId))
        {
            matches = displays.FindAll(d => Same(WithoutPort(d.Id), WithoutPort(savedId)));
        }

        return matches.Count > 0 ? matches : displays.FindAll(d => Same(d.Name, savedId));
    }

    private bool IsExactly(string? savedId) => Same(Id, savedId);

    private static bool IsEdid(string id) => id.StartsWith(EdidPrefix, StringComparison.OrdinalIgnoreCase);

    private static string WithoutPort(string id)
    {
        var separator = IsEdid(id) ? id.LastIndexOf(PortSeparator) : -1;
        return separator < 0 ? id : id[..separator];
    }

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}