using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Feedback;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeOsd : IOsdService
{
    public List<OsdRequest> Shown { get; } = [];

    public bool HasSystemOsd => false;

    public void Show(OsdRequest request) => Shown.Add(request);

    public Task<ScreenPosition?> PickPositionAsync(OsdConfig current, bool darkTheme) => Task.FromResult<ScreenPosition?>(null);

    public void Dispose()
    {
    }
}