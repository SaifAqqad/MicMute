using MicMute.Core.Diagnostics;
using MicMute.Core.Localization;
using MicMute.Platform.Linux.DBus;
using RentADeveloper.ResXLocalization;
using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.Gnome;

/// <summary>
/// Turning the extension on from the Permissions page, and asking GNOME Shell why it isn't running
/// when it doesn't come up, so the page can say so instead of leaving the row unchanged.
/// </summary>
public static partial class GnomeShellExtension
{
    // GNOME Shell's ExtensionState values, as GetExtensionInfo reports them.
    private const double StateActive = 1;
    private const double StateError = 3;
    private const double StateOutOfDate = 4;

    /// <summary>Enables the extension, or lists it as enabled so it starts at the next login.</summary>
    /// <returns>True when GNOME Shell turned it on right away; false when it starts at the next login.</returns>
    /// <exception cref="InvalidOperationException">GNOME's extension settings couldn't be changed.</exception>
    public static async Task<bool> TurnOnAsync()
    {
        // Only works when the Shell already knows the extension: it found it at login, or installed it itself.
        try
        {
            if (await EnableAsync().ConfigureAwait(false))
            {
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Gnome", $"EnableExtension failed: {ex.Message}");
        }

        // Otherwise list it as enabled, so GNOME Shell starts it when it loads extensions at login.
        await UpdateExtensionListAsync("enabled-extensions", add: true).ConfigureAwait(false);
        await UpdateExtensionListAsync("disabled-extensions", add: false).ConfigureAwait(false);
        IsPendingLogin = true;
        return false;
    }

    /// <summary>
    /// Waits for the extension to claim its bus name, which it does a moment after GNOME enables it.
    /// </summary>
    /// <returns>Null once it's running, otherwise why it isn't, for the user.</returns>
    public static async Task<string?> WaitUntilRunningAsync()
    {
        for (var i = 0; i < 30 && !Available; i++)
        {
            await Task.Delay(100).ConfigureAwait(false);
        }

        return Available ? null : await WhyNotRunningAsync().ConfigureAwait(false);
    }

    private static async Task<string> WhyNotRunningAsync()
    {
        if ((await RunGSettingsAsync("get", "org.gnome.shell", "disable-user-extensions").ConfigureAwait(false))?.Trim() == "true")
        {
            return Localizer.Current.Get(StringsKeys.permissions_gnome_extensionsOff);
        }

        try
        {
            var info = await Bus.CallAsync("org.gnome.Shell.Extensions", "/org/gnome/Shell/Extensions", "org.gnome.Shell.Extensions", "GetExtensionInfo", "s",
                (ref MessageWriter w) => w.WriteString(Uuid), m => m.GetBodyReader().ReadDictionaryOfStringToVariantValue()).ConfigureAwait(false);
            var state = info.TryGetValue("state", out var s) ? s.GetDouble() : 0;
            var error = info.TryGetValue("error", out var e) ? e.GetString() : string.Empty;
            Log.Warn("Gnome", $"The GNOME Shell extension isn't running (state {state}{(error.Length > 0 ? $": {error}" : string.Empty)})");
            switch (state)
            {
                case StateOutOfDate:
                    return Localizer.Current.Get(StringsKeys.permissions_gnome_outOfDate);
                case StateError when error.Length > 0:
                    return Localizer.Current.Get(StringsKeys.permissions_gnome_startFailed, MessageArguments.FromValues(error));
                case StateActive:
                    return Localizer.Current.Get(StringsKeys.permissions_gnome_noAnswer);
            }
        }
        catch (Exception ex)
        {
            Log.Debug("Gnome", $"GetExtensionInfo failed: {ex.Message}");
        }

        return Localizer.Current.Get(StringsKeys.permissions_gnome_notStarted);
    }
}