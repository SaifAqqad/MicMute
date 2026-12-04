using MicMute.Core.Diagnostics;
using MicMute.Core.Hotkeys;
using MicMute.Core.Localization;
using MicMute.Core.Platform;
using RentADeveloper.ResXLocalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using static MicMute.Platform.Linux.Input.LibC;

namespace MicMute.Platform.Linux.Input;

/// <summary>Grants "Direct input" access with a udev rule (uaccess: only the active local user).</summary>
public static class DirectInputPermissions
{
    public const string UdevRulePath = "/etc/udev/rules.d/70-micmute-input.rules";

    public static bool HasAccess() => EvdevInputBackend.HasAccess();


    public const string UdevRule = """
        # MicMute: let the active local user read keyboards and mice for global hotkeys ("Direct input"),
        # and create a virtual keyboard so blocking hotkeys can re-emit the keys they don't use.
        # Installed by MicMute (https://github.com/SaifAqqad/MicMute). Remove this file to revoke access.
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_KEYBOARD}=="1", TAG+="uaccess"
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_KEY}=="1", TAG+="uaccess"
        SUBSYSTEM=="input", KERNEL=="event*", ENV{ID_INPUT_MOUSE}=="1", TAG+="uaccess"
        KERNEL=="uinput", SUBSYSTEM=="misc", TAG+="uaccess", OPTIONS+="static_node=uinput"
        """;

    /// <summary>Installs the udev rule with pkexec (asks for the admin password via polkit).</summary>
    /// <returns>Error message, or null on success.</returns>
    public static async Task<string?> InstallUdevRuleAsync()
    {
        var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"micmute-{Environment.ProcessId}.rules");
        await File.WriteAllTextAsync(temp, UdevRule + "\n").ConfigureAwait(false);
        try
        {
            var script = $"install -m 0644 '{temp}' '{UdevRulePath}' && udevadm control --reload-rules && udevadm trigger --subsystem-match=input --subsystem-match=misc --action=change";
            var info = new ProcessStartInfo("pkexec", ["/bin/sh", "-c", script]) { RedirectStandardError = true, UseShellExecute = false };
            using var process = Process.Start(info) ?? throw new InvalidOperationException("Can't start pkexec");
            var error = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                return process.ExitCode is 126 or 127 ? Localizer.Current.Get(StringsKeys.permissions_evdev_cancelled) : Localizer.Current.Get(StringsKeys.permissions_evdev_failed, MessageArguments.FromValues(error.Trim()));
            }

            // udev applies the ACLs asynchronously.
            for (var i = 0; i < 20 && !EvdevInputBackend.HasAccess(); i++)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }

            return EvdevInputBackend.HasAccess() ? null : Localizer.Current.Get(StringsKeys.permissions_evdev_relogin);
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public static bool IsUdevRuleInstalled() => File.Exists(UdevRulePath) || File.Exists("/usr/lib/udev/rules.d/70-micmute-input.rules");
}