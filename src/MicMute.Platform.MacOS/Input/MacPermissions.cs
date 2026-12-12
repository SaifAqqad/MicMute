using MicMute.Core.Diagnostics;
using MicMute.Platform.MacOS.Native;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Input;

/// <summary>
/// The two permissions hotkeys need: Input Monitoring to see keys, Accessibility to block them.
/// macOS answers a process once and then repeats that answer, also for requests and after the user
/// changed the setting. So MicMute starts itself briefly as a helper to ask and to look again.
/// </summary>
[SupportedOSPlatform("macos")]
public static partial class MacPermissions
{
    /// <summary>Launch option that makes MicMute run as the helper; followed by one of the requests below.</summary>
    public const string HelperOption = "--mac-permission-helper";

    private const string CheckRequest = "check";
    private const string InputMonitoringRequest = "input-monitoring";

    // Exit code of a check. The marker tells it apart from a crash or a failed start.
    private const int CheckedMarker = 0x40;
    private const int InputMonitoringBit = 1;
    private const int AccessibilityBit = 2;

    private const string Source = "Permissions";
    private const string PromptBundleId = "com.apple.accessibility.universalAccessAuthWarn";
    private const int NSApplicationActivateIgnoringOtherApps = 2;
    private const int IOHIDRequestTypePostEvent = 0;
    private const int IOHIDRequestTypeListenEvent = 1;
    private const int IOHIDAccessTypeGranted = 0;

    private const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string AppServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
    private const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";

    private static readonly TimeSpan HelperTimeout = TimeSpan.FromSeconds(5);

    /// <summary>How long to keep looking for a change after asking, so an ignored prompt doesn't cost anything for long.</summary>
    private static readonly TimeSpan WatchTime = TimeSpan.FromMinutes(10);

    private static long WatchUntil;
    private static volatile int Granted;

    public static bool HasInputMonitoring => (Granted & InputMonitoringBit) != 0 || IsGrantedToProcess(IOHIDRequestTypeListenEvent);

    /// <summary>
    /// Checked through the event access it includes: AXIsProcessTrusted would record MicMute as
    /// denied just for asking, and macOS then turns down Input Monitoring too.
    /// </summary>
    public static bool HasAccessibility => (Granted & AccessibilityBit) != 0 || IsGrantedToProcess(IOHIDRequestTypePostEvent);

    /// <summary>Looks for permissions turned on since they were asked for. Takes a moment, so not for the UI thread.</summary>
    public static void Refresh()
    {
        if (Environment.TickCount64 < Interlocked.Read(ref WatchUntil) && RunHelper(CheckRequest) is { } code && (code & CheckedMarker) != 0)
        {
            Granted = code & ~CheckedMarker;
        }
    }

    /// <summary>
    /// Asks for Input Monitoring. MicMute is only listed in System Settings once the prompt is
    /// answered, and the prompt has a button that goes there.
    /// </summary>
    /// <returns>False if macOS may not have prompted, because the earlier answer still stands.</returns>
    public static async Task<bool> RequestInputMonitoringAsync()
    {
        Watch();
        var prompts = await Task.Run(() =>
        {
            // A denied Accessibility record makes macOS turn this request down without listing MicMute.
            if (!HasAccessibility)
            {
                ForgetAnswer("Accessibility");
            }

            var forgotten = ForgetAnswer("ListenEvent");
            return RunHelper(InputMonitoringRequest) == 0 && forgotten;
        });
        await ShowPromptAsync();
        return prompts;
    }

    /// <summary>Asks for Accessibility.</summary>
    /// <inheritdoc cref="RequestInputMonitoringAsync" path="/returns"/>
    public static async Task<bool> RequestAccessibilityAsync()
    {
        Watch();
        var prompts = await Task.Run(() => ForgetAnswer("Accessibility"));
        PromptForAccessibility();
        await ShowPromptAsync();
        return prompts;
    }

    /// <summary>What the helper process does instead of starting the app.</summary>
    /// <returns>The exit code.</returns>
    public static int RunAsHelper(string request)
    {
        switch (request)
        {
            case CheckRequest:
                return CheckedMarker
                    | (IsGrantedToProcess(IOHIDRequestTypeListenEvent) ? InputMonitoringBit : 0)
                    | (IsGrantedToProcess(IOHIDRequestTypePostEvent) ? AccessibilityBit : 0);
            case InputMonitoringRequest:
                CGRequestListenEventAccess();
                return 0;
            default:
                return 64;
        }
    }

    private static void Watch() => Interlocked.Exchange(ref WatchUntil, Environment.TickCount64 + (long)WatchTime.TotalMilliseconds);

    private static bool IsGrantedToProcess(int requestType) => IOHIDCheckAccess(requestType) == IOHIDAccessTypeGranted;

    private static void PromptForAccessibility()
    {
        using var pool = new AutoreleasePool();
        var key = ObjC.NSString("AXTrustedCheckOptionPrompt");
        var yes = ObjC.Send(ObjC.Class("NSNumber"), ObjC.Sel("numberWithBool:"), 1);
        AXIsProcessTrustedWithOptions(ObjC.Send(ObjC.Class("NSDictionary"), ObjC.Sel("dictionaryWithObject:forKey:"), yes, key));
    }

    /// <summary>
    /// Brings macOS's prompt to the front. Being from another app, it opens behind MicMute's window
    /// when that's the active one, which looks like nothing happened.
    /// </summary>
    private static async Task ShowPromptAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await Task.Delay(200); // the prompt's process may still be starting
            if (ActivatePrompt())
            {
                return;
            }
        }
    }

    private static bool ActivatePrompt()
    {
        using var pool = new AutoreleasePool();
        var apps = ObjC.Send(ObjC.Class("NSRunningApplication"), ObjC.Sel("runningApplicationsWithBundleIdentifier:"), ObjC.NSString(PromptBundleId));
        var prompt = ObjC.Send(apps, ObjC.Sel("firstObject"));
        return prompt != 0 && ObjC.SendBool(prompt, ObjC.Sel("activateWithOptions:"), NSApplicationActivateIgnoringOtherApps);
    }

    /// <summary>
    /// Clears macOS's record for MicMute so it asks again. Besides an earlier "no", this clears a
    /// record left by another version: its switch still shows as on, but doesn't apply to this one.
    /// </summary>
    private static bool ForgetAnswer(string service)
    {
        using var pool = new AutoreleasePool();
        var bundle = ObjC.Send(ObjC.Class("NSBundle"), ObjC.Sel("mainBundle"));
        return ObjC.FromNSString(ObjC.Send(bundle, ObjC.Sel("bundleIdentifier"))) is { Length: > 0 } id // none outside an app bundle
            && Run("/usr/bin/tccutil", "reset", service, id) == 0;
    }

    private static int? RunHelper(string request) =>
        Environment.ProcessPath is { } exe ? Run(exe, HelperOption, request) : null;

    /// <returns>The exit code, or null if it didn't start or finish.</returns>
    private static int? Run(string file, params string[] args)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true });
            return process?.WaitForExit(HelperTimeout) == true ? process.ExitCode : null;
        }
        catch (Exception ex)
        {
            Log.Warn(Source, $"Couldn't run {Path.GetFileName(file)}: {ex.Message}");
            return null;
        }
    }

    [LibraryImport(CG)] private static partial byte CGRequestListenEventAccess();
    [LibraryImport(AppServices)] private static partial byte AXIsProcessTrustedWithOptions(nint options);
    [LibraryImport(IOKit)] private static partial int IOHIDCheckAccess(int requestType);
}