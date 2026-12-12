using System.Diagnostics;
using System.Runtime.Versioning;

namespace MicMute.App.Hosting;

/// <summary>Restarting on macOS, which a newly granted permission can need.</summary>
internal sealed partial class AppHost
{
    /// <summary>Waits for this process to end, since MicMute only runs once, and then opens the app again.</summary>
    private const string ReopenScript = "while kill -0 \"$0\" 2>/dev/null; do sleep 0.1; done; exec \"$@\"";

    [SupportedOSPlatform("macos")]
    public void RestartOnMac()
    {
        if (Environment.ProcessPath is not { } exe)
        {
            return;
        }

        // Through "open", so the new process counts as the app itself and not as part of this one.
        var bundleEnd = exe.LastIndexOf(".app/Contents/MacOS/", StringComparison.Ordinal);
        string[] command = bundleEnd > 0 ? ["/usr/bin/open", "-a", exe[..(bundleEnd + ".app".Length)]] : [exe];
        string[] config = _options.ConfigPath is not { } path ? [] : bundleEnd > 0 ? ["--args", "--config", path] : ["--config", path];
        Process.Start("/bin/sh", ["-c", ReopenScript, $"{Environment.ProcessId}", .. command, .. config])?.Dispose();
        Exit();
    }
}