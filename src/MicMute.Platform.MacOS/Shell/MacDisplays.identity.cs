using MicMute.Core.Platform.Shell;
using MicMute.Platform.MacOS.Native;
using System.Runtime.InteropServices;

namespace MicMute.Platform.MacOS.Shell;

/// <summary>Telling displays apart, for which macOS needs no permission.</summary>
public static unsafe partial class MacDisplays
{
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string ColorSync = "/System/Library/Frameworks/ColorSync.framework/ColorSync";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <summary>
    /// The display with a CGDirectDisplayID, which itself changes between connections. macOS's own UUID
    /// for it stands in for the port, to tell displays without a serial apart.
    /// </summary>
    public static DisplayIdentity Identify(uint display, string? name)
    {
        var edid = MonitorEdid.FromNumbers(CGDisplayVendorNumber(display), CGDisplayModelNumber(display), CGDisplaySerialNumber(display));
        return edid.Identify(Uuid(display) ?? $"unit{CGDisplayUnitNumber(display)}", name);
    }

    private static string? Uuid(uint display)
    {
        var uuid = CGDisplayCreateUUIDFromDisplayID(display);
        if (uuid == 0)
        {
            return null;
        }

        var text = CFUUIDCreateString(0, uuid);
        try
        {
            return ObjC.FromCFString(text);
        }
        finally
        {
            ObjC.CFRelease(uuid);
            if (text != 0)
            {
                ObjC.CFRelease(text);
            }
        }
    }

    [LibraryImport(CoreGraphics)] private static partial uint CGDisplayVendorNumber(uint display);
    [LibraryImport(CoreGraphics)] private static partial uint CGDisplayModelNumber(uint display);
    [LibraryImport(CoreGraphics)] private static partial uint CGDisplaySerialNumber(uint display);
    [LibraryImport(CoreGraphics)] private static partial uint CGDisplayUnitNumber(uint display);
    [LibraryImport(ColorSync)] private static partial nint CGDisplayCreateUUIDFromDisplayID(uint display);
    [LibraryImport(CoreFoundation)] private static partial nint CFUUIDCreateString(nint allocator, nint uuid);
}