using MicMute.Core.Actions;
using MicMute.Core.Config;
using MicMute.Core.Platform.Feedback;
using System.Text;

namespace MicMute.Core.Tests.Fakes;

internal sealed class FakeLighting(string kind) : ILightingService
{
    public string Kind => kind;

    public bool IsAvailable { get; set; } = true;

    public bool IsPaused { get; set; }

    /// <summary>The colors of every request, in the order they arrived.</summary>
    public List<string> Colors { get; } = [];

    public List<IReadOnlyList<LightingRequest>> Sets { get; } = [];

    public void SetColors(IReadOnlyList<LightingRequest> requests)
    {
        Sets.Add(requests);
        Colors.AddRange(requests.Select(r => r.Color));
    }

    public void Reset()
    {
    }

    public void Dispose()
    {
    }
}