using Avalonia.Threading;
using MicMute.App.ViewModels;
using MicMute.Core.Config;
using MicMute.Core.Hotkeys;
using MicMute.Core.Migration;

namespace MicMute.App.Settings;

internal sealed class RecordingSubscription(Action action) : IDisposable
{
    public void Dispose() => action();
}