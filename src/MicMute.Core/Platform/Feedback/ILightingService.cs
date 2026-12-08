namespace MicMute.Core.Platform.Feedback;

/// <summary>An RGB lighting integration (ASUS Aura Sync, OpenRGB).</summary>
public interface ILightingService : IDisposable
{
    /// <summary>"AuraSync" or "OpenRGB".</summary>
    string Kind { get; }

    bool IsAvailable { get; }

    bool IsPaused { get; set; }

    /// <summary>
    /// Sets the colors every lighting action of the active profile wants, replacing the previous
    /// set; later requests win where they overlap. Never blocks the caller. Services that can see
    /// devices come and go keep these colors applied to them.
    /// </summary>
    void SetColors(IReadOnlyList<LightingRequest> requests);

    /// <summary>Releases control and re-takes it (v1 tray: Aura Sync ▸ Reset).</summary>
    void Reset();

    /// <summary>The devices this service can color, or null when it can't list them right now.</summary>
    Task<IReadOnlyList<LightingDevice>?> GetDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<LightingDevice>?>(null);
}