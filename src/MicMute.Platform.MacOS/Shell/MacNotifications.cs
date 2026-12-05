using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Feedback;
using MicMute.Core.Resources;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>Notifications through Notification Center (osascript works without a signed bundle).</summary>
[SupportedOSPlatform("macos")]
public sealed class MacNotifications : INotificationService
{
    public void Notify(string title, string message)
    {
        try
        {
            static string Escape(string s) => s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
            Process.Start(new ProcessStartInfo("/usr/bin/osascript", ["-e", $"display notification \"{Escape(message)}\" with title \"{Escape(title)}\""]) { UseShellExecute = false })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn("Notify", ex.Message);
        }
    }
}