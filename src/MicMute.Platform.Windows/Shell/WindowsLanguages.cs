using System.Runtime.Versioning;
using static MicMute.Platform.Windows.Native.Win32;

namespace MicMute.Platform.Windows.Shell;

/// <summary>The user's display languages from Settings ▸ Time &amp; language, most preferred first.</summary>
[SupportedOSPlatform("windows")]
public static class WindowsLanguages
{
    /// <summary>BCP 47 tags such as "ar-SA"; empty if Windows can't say.</summary>
    public static unsafe IReadOnlyList<string> Preferred()
    {
        uint length = 0;
        if (!GetUserPreferredUILanguages(MUI_LANGUAGE_NAME, out _, null, ref length) || length == 0)
        {
            return [];
        }

        var buffer = new char[length];
        fixed (char* p = buffer)
        {
            if (!GetUserPreferredUILanguages(MUI_LANGUAGE_NAME, out _, p, ref length))
            {
                return [];
            }
        }

        // A list of null-terminated names, ending with an empty one.
        return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }
}