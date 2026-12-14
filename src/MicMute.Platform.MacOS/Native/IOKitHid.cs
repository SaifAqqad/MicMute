using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Native;

/// <summary>IOKit HID Manager and the CoreFoundation collections it takes.</summary>
[SupportedOSPlatform("macos")]
internal static unsafe partial class IOKitHid
{
    private const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    public const int kCFNumberSInt32Type = 3;
    public const uint kIOHIDOptionsTypeNone = 0;

    [LibraryImport(IOKit)] public static partial nint IOHIDManagerCreate(nint allocator, uint options);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerSetDeviceMatchingMultiple(nint manager, nint multiple);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerRegisterDeviceMatchingCallback(nint manager, delegate* unmanaged<nint, int, nint, nint, void> callback, nint context);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerRegisterDeviceRemovalCallback(nint manager, delegate* unmanaged<nint, int, nint, nint, void> callback, nint context);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerRegisterInputValueCallback(nint manager, delegate* unmanaged<nint, int, nint, nint, void> callback, nint context);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerScheduleWithRunLoop(nint manager, nint runLoop, nint mode);
    [LibraryImport(IOKit)] public static partial void IOHIDManagerUnscheduleFromRunLoop(nint manager, nint runLoop, nint mode);
    [LibraryImport(IOKit)] public static partial int IOHIDManagerOpen(nint manager, uint options);
    [LibraryImport(IOKit)] public static partial int IOHIDManagerClose(nint manager, uint options);
    [LibraryImport(IOKit)] public static partial nint IOHIDDeviceGetProperty(nint device, nint key);
    [LibraryImport(IOKit)] public static partial void IOHIDDeviceRegisterInputReportCallback(nint device, byte* report, nint length, delegate* unmanaged<nint, int, nint, int, uint, byte*, nint, void> callback, nint context);
    [LibraryImport(IOKit)] public static partial nint IOHIDValueGetElement(nint value);
    [LibraryImport(IOKit)] public static partial nint IOHIDValueGetIntegerValue(nint value);
    [LibraryImport(IOKit)] public static partial nint IOHIDElementGetDevice(nint element);
    [LibraryImport(IOKit)] public static partial uint IOHIDElementGetUsagePage(nint element);
    [LibraryImport(IOKit)] public static partial uint IOHIDElementGetUsage(nint element);
    [LibraryImport(IOKit)] public static partial nint IOHIDElementGetLogicalMin(nint element);
    [LibraryImport(IOKit)] public static partial nint IOHIDElementGetLogicalMax(nint element);

    [LibraryImport(CF)] public static partial nint CFDictionaryCreateMutable(nint allocator, nint capacity, nint keyCallbacks, nint valueCallbacks);
    [LibraryImport(CF)] public static partial void CFDictionarySetValue(nint dict, nint key, nint value);
    [LibraryImport(CF)] public static partial nint CFArrayCreateMutable(nint allocator, nint capacity, nint callbacks);
    [LibraryImport(CF)] public static partial void CFArrayAppendValue(nint array, nint value);
    [LibraryImport(CF)] public static partial nint CFNumberCreate(nint allocator, int type, void* value);

    /// <summary>kCFTypeDictionaryKeyCallBacks and friends are structs exported as data: their address is what's passed.</summary>
    public static nint DictionaryKeyCallbacks => Export("kCFTypeDictionaryKeyCallBacks");

    public static nint DictionaryValueCallbacks => Export("kCFTypeDictionaryValueCallBacks");

    public static nint ArrayCallbacks => Export("kCFTypeArrayCallBacks");

    private static nint Export(string name) => NativeLibrary.GetExport(NativeLibrary.Load(CF), name);

    /// <summary>A retained CFNumber.</summary>
    public static nint Number(int value) => CFNumberCreate(0, kCFNumberSInt32Type, &value);

    /// <summary>An integer property of a device (VendorID, ProductID), or 0.</summary>
    public static int IntProperty(nint device, string key)
    {
        var name = ObjC.CFString(key);
        try
        {
            var number = IOHIDDeviceGetProperty(device, name);
            int value = 0;
            return number != 0 && ObjC.CFNumberGetValue(number, kCFNumberSInt32Type, &value) ? value : 0;
        }
        finally
        {
            ObjC.CFRelease(name);
        }
    }

    public static string? StringProperty(nint device, string key)
    {
        var name = ObjC.CFString(key);
        try
        {
            return ObjC.FromCFString(IOHIDDeviceGetProperty(device, name));
        }
        finally
        {
            ObjC.CFRelease(name);
        }
    }
}