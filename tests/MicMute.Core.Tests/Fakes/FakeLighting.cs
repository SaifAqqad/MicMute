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

    public List<string> Colors { get; } = [];

    public void SetColor(string hexColor, string? deviceFilter = null) => Colors.Add(hexColor);

    public void Reset()
    {
    }

    public void Dispose()
    {
    }
}