using System.Runtime.Versioning;
using static MicMute.Platform.MacOS.Native.ObjC;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>The user's preferred languages from System Settings ▸ General ▸ Language &amp; Region.</summary>
[SupportedOSPlatform("macos")]
public static class MacLanguages
{
    /// <summary>BCP 47 tags such as "ar-JO" or "zh-Hans-CN", most preferred first.</summary>
    public static IReadOnlyList<string> Preferred()
    {
        // Apps opened from Finder have no LANG, so the POSIX variables can't be relied on here.
        var array = CFLocaleCopyPreferredLanguages();
        if (array == 0)
        {
            return [];
        }

        try
        {
            var count = CFArrayGetCount(array);
            var result = new List<string>((int)count);
            for (nint i = 0; i < count; i++)
            {
                if (FromCFString(CFArrayGetValueAtIndex(array, i)) is { Length: > 0 } tag)
                {
                    result.Add(tag);
                }
            }

            return result;
        }
        finally
        {
            CFRelease(array);
        }
    }
}