using MicMute.Core.Config;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform.Shell;
using MicMute.Core.Resources;
using MicMute.Platform.Windows.Native;
using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>
/// Start on boot: the HKCU Run key by default (shows in Task Manager ▸ Startup apps), or a Task
/// Scheduler task with highest privileges for "Start as administrator" (the reason v1 used tasks).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsAutostart : IAutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "MicMute";
    private const string TaskName = "MicMute";

    public bool IsEnabled => (RunKeyPresent() && !DisabledInTaskManager()) || TaskExists();

    public bool SupportsElevated => true;

    public bool IsElevated => TaskExists();

    public static bool IsProcessElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool RunKeyPresent()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    /// <summary>Task Manager stores "disabled" as a StartupApproved value whose first byte is odd.</summary>
    private static bool DisabledInTaskManager()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return key?.GetValue(ValueName) is byte[] { Length: > 0 } data && (data[0] & 1) == 1;
    }

    private static bool TaskExists() => RunSchtasks($"/Query /TN \"{TaskName}\"", out _) == 0;

    public string? SetEnabled(bool enabled, bool elevated, string arguments)
    {
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MicMute.exe");
        try
        {
            // Only one mechanism at a time.
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                run.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            if (TaskExists())
            {
                RunSchtasks($"/Delete /TN \"{TaskName}\" /F", out _);
            }

            if (!enabled)
            {
                return null;
            }

            if (!elevated)
            {
                using var run = Registry.CurrentUser.CreateSubKey(RunKey);
                run.SetValue(ValueName, $"\"{exe}\" {arguments}".Trim());
                using var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey);
                approved.SetValue(ValueName, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                return null;
            }

            var xml = $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo><Description>Start MicMute at sign-in (as administrator)</Description></RegistrationInfo>
                  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{WindowsIdentity.GetCurrent().Name}</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>
                  <Principals><Principal id="Author"><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <Priority>4</Priority>
                  </Settings>
                  <Actions Context="Author"><Exec><Command>{System.Security.SecurityElement.Escape(exe)}</Command><Arguments>{System.Security.SecurityElement.Escape(arguments)}</Arguments><WorkingDirectory>{System.Security.SecurityElement.Escape(Path.GetDirectoryName(exe))}</WorkingDirectory></Exec></Actions>
                </Task>
                """;
            var file = Path.Combine(Path.GetTempPath(), $"micmute-task-{Environment.ProcessId}.xml");
            File.WriteAllText(file, xml, Encoding.Unicode);
            try
            {
                // Creating a highest-privileges task needs elevation: schtasks runs through UAC if we aren't elevated.
                var code = IsProcessElevated()
                    ? RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{file}\" /F", out var output)
                    : RunElevated("schtasks.exe", $"/Create /TN \"{TaskName}\" /XML \"{file}\" /F", out output);
                return code == 0 ? null : $"schtasks failed ({code}): {output}";
            }
            finally
            {
                File.Delete(file);
            }
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private static int RunSchtasks(string args, out string output)
    {
        var info = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(info)!;
        output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(10_000);
        return process.ExitCode;
    }

    private static int RunElevated(string file, string args, out string output)
    {
        output = string.Empty;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })!;
            process.WaitForExit(30_000);
            return process.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            output = "The administrator prompt was cancelled.";
            return 1223;
        }
    }

    /// <summary>Folders of the exe referenced by v1's scheduled task or Startup shortcut (to find old configs).</summary>
    public static IEnumerable<string> FindLegacyInstallDirectories()
    {
        if (RunSchtasks($"/Query /TN \"{TaskName}\" /XML", out var xml) == 0)
        {
            var start = xml.IndexOf("<Command>", StringComparison.Ordinal);
            var end = xml.IndexOf("</Command>", StringComparison.Ordinal);
            if (start >= 0 && end > start)
            {
                var command = xml[(start + 9)..end].Trim('"');
                if (Path.GetDirectoryName(command) is { } dir)
                {
                    yield return dir;
                }
            }
        }
        var shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "MicMute.lnk");
        if (File.Exists(shortcut) && ShortcutTarget(shortcut) is { } target && Path.GetDirectoryName(target) is { } shortcutDir)
        {
            yield return shortcutDir;
        }
    }

    /// <summary>Reads the target path from a .lnk file (LinkInfo local base path).</summary>
    private static string? ShortcutTarget(string lnk)
    {
        try
        {
            var bytes = File.ReadAllBytes(lnk);
            var flags = BitConverter.ToUInt32(bytes, 0x14);
            var offset = 0x4C;
            if ((flags & 0x1) != 0)
            {
                offset += 2 + BitConverter.ToUInt16(bytes, offset); // skip IDList
            }

            if ((flags & 0x2) == 0)
            {
                return null;
            }

            var localPathOffset = BitConverter.ToUInt32(bytes, offset + 0x10);
            var start = offset + (int)localPathOffset;
            var end = Array.IndexOf(bytes, (byte)0, start);
            return Encoding.Default.GetString(bytes, start, end - start);
        }
        catch
        {
            return null;
        }
    }
}