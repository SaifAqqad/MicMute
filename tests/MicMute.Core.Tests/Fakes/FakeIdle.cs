using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Platform.Shell;

namespace MicMute.Core.Tests.Fakes;

public sealed class FakeIdle : IIdleService
{
    public TimeSpan Idle { get; set; }

    public TimeSpan? GetIdleTime() => Idle;
}