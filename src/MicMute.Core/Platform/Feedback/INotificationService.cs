using MicMute.Core.Config;
using MicMute.Core.Hotkeys;

namespace MicMute.Core.Platform.Feedback;

public interface INotificationService
{
    void Notify(string title, string message);
}