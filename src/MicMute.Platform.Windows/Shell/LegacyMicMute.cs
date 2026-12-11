using MicMute.Core.Diagnostics;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>
/// MicMute 1.x left running or starting at sign-in after its settings came over. It reacts to the
/// same hotkeys (one press then toggles twice), and its startup task has the name 2.x's elevated
/// one uses, so the setup offers to close it and stop it starting.
/// </summary>
[SupportedOSPlatform("windows")]
public static class LegacyMicMute
{
    private const string Source = "Legacy";

    /// <summary>The ID of AutoHotkey's own "Exit" command: the script runs its exit routine.</summary>
    private const nint AhkExitCommand = 65405;

    /// <summary>1.x is running.</summary>
    public static bool IsRunning() => FindRunning().Count > 0;

    /// <summary>1.x's startup task or Startup folder shortcut starts it at sign-in.</summary>
    public static bool StartsAtSignIn() => HasTask() || HasShortcut();

    /// <summary>Closes 1.x and removes what starts it. Returns why something is left, or null.</summary>
    public static string? Retire()
    {
        // Anything elevated runs in one go, so one administrator prompt covers it.
        List<string> asAdmin = [];
        foreach (var pid in FindRunning())
        {
            if (!Close(pid))
            {
                asAdmin.Add($"taskkill /F /PID {pid}");
            }
        }

        if (HasTask() && WindowsAutostart.RunSchtasks("/Delete /TN \"MicMute\" /F", out _) != 0)
        {
            asAdmin.Add("schtasks /Delete /TN \"MicMute\" /F");
        }

        string? error = null;
        if (asAdmin.Count > 0)
        {
            var code = WindowsAutostart.RunElevated("cmd.exe", "/c " + string.Join(" & ", asAdmin), out var output);
            if (code == 1223)
            {
                error = output;
            }
        }

        if (HasShortcut())
        {
            try
            {
                File.Delete(WindowsAutostart.LegacyShortcut);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error ??= ex.Message;
            }
        }

        if (IsRunning())
        {
            error ??= "MicMute 1.x is still running";
        }
        else if (StartsAtSignIn())
        {
            error ??= "MicMute 1.x still starts at sign-in";
        }

        Log.Info(Source, error is null ? "Closed MicMute 1.x and stopped it starting at sign-in" : $"Couldn't retire MicMute 1.x: {error}");
        return error;
    }

    private static bool HasTask() => WindowsAutostart.TaskCommand() is { } command && IsLegacyExe(command);

    private static bool HasShortcut() =>
        File.Exists(WindowsAutostart.LegacyShortcut) && WindowsAutostart.ShortcutTarget(WindowsAutostart.LegacyShortcut) is { } target && IsLegacyExe(target);

    /// <summary>A MicMute 1.x exe: another file than this one, with a 1.x version.</summary>
    private static bool IsLegacyExe(string path)
    {
        try
        {
            return !WindowsAutostart.IsSamePath(path, WindowsAutostart.OwnExe)
                && File.Exists(path)
                && FileVersionInfo.GetVersionInfo(path).FileMajorPart == 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static List<int> FindRunning()
    {
        List<int> found = [];
        foreach (var process in Process.GetProcessesByName("MicMute"))
        {
            using (process)
            {
                if (process.Id != Environment.ProcessId && ProcessPath((uint)process.Id) is { } path && IsLegacyExe(path))
                {
                    found.Add(process.Id);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Asks 1.x to exit as its tray menu's Exit would, so it puts things back as it does on exit, and
    /// ends it if it hasn't after a few seconds. False when only the administrator prompt can: an
    /// elevated 1.x takes neither messages nor orders from a process that isn't.
    /// </summary>
    private static bool Close(int pid)
    {
        if (IsProcessElevated((uint)pid) && !WindowsAutostart.IsProcessElevated())
        {
            return false;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            for (var window = FindWindowExW(0, 0, "AutoHotkey", null); window != 0; window = FindWindowExW(0, window, "AutoHotkey", null))
            {
                if (GetWindowThreadProcessId(window, out var owner) != 0 && owner == pid)
                {
                    PostMessageW(window, WM_COMMAND, AhkExitCommand, 0);
                }
            }

            if (!process.WaitForExit(5_000))
            {
                Log.Info(Source, $"MicMute 1.x ({pid}) didn't exit; ending it");
                process.Kill();
                process.WaitForExit(3_000);
            }

            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true; // already gone
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Debug(Source, $"Can't close MicMute 1.x ({pid}): {ex.Message}");
            return false;
        }
    }
}