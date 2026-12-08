using MicMute.Core.Platform.Feedback;

namespace MicMute.App.Settings;

/// <summary>RGB lighting devices for the OpenRGB action's device picker.</summary>
internal sealed partial class SettingsHost
{
    public async Task<IReadOnlyList<LightingDevice>?> GetLightingDevicesAsync()
    {
        if (host.Services.Lighting.FirstOrDefault(l => l.Kind == "OpenRGB") is not { } openRgb)
        {
            return null;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            return await openRgb.GetDevicesAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}