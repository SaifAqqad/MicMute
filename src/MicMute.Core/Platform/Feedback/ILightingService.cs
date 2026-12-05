namespace MicMute.Core.Platform.Feedback;

/// <summary>An RGB lighting integration (ASUS Aura Sync, OpenRGB).</summary>
public interface ILightingService : IDisposable
{
    /// <summary>"AuraSync" or "OpenRGB".</summary>
    string Kind { get; }

    bool IsAvailable { get; }

    bool IsPaused { get; set; }

    /// <summary>Sets all (filtered) devices to a color. Latest call wins; never blocks the caller.</summary>
    void SetColor(string hexColor, string? deviceFilter = null);

    /// <summary>Releases control and re-takes it (v1 tray: Aura Sync ▸ Reset).</summary>
    void Reset();
}