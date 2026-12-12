using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace MicMute.Platform.MacOS.Native;

/// <summary>Minimal Objective-C runtime and CoreFoundation interop (no Xamarin/.NET macOS workload needed).</summary>
[SupportedOSPlatform("macos")]
internal static unsafe partial class ObjC
{
    private const string Lib = "/usr/lib/libobjc.A.dylib";
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string LibSystem = "/usr/lib/libSystem.dylib";

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint objc_getClass(string name);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint sel_registerName(string name);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint objc_allocateClassPair(nint superclass, string name, nint extraBytes);
    [LibraryImport(Lib)] public static partial void objc_registerClassPair(nint cls);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)][return: MarshalAs(UnmanagedType.U1)] public static partial bool class_addMethod(nint cls, nint selector, nint implementation, string types);

    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector, nint a);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector, nint a, nint b);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector, nint a, nint b, nint c);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector, double a);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint Send(nint receiver, nint selector, float a);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial nint SendLong(nint receiver, nint selector, long a);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")][return: MarshalAs(UnmanagedType.U1)] public static partial bool SendBool(nint receiver, nint selector);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")][return: MarshalAs(UnmanagedType.U1)] public static partial bool SendBool(nint receiver, nint selector, nint a);
    [LibraryImport(Lib, EntryPoint = "objc_msgSend")] public static partial long SendInt(nint receiver, nint selector);

    public static nint Class(string name) => objc_getClass(name);

    public static nint Sel(string name) => sel_registerName(name);

    public static nint New(string className) => Send(Send(Class(className), Sel("alloc")), Sel("init"));

    /// <summary>Autoreleased NSString.</summary>
    public static nint NSString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value + "\0");
        fixed (byte* p = bytes)
        {
            return Send(Class("NSString"), Sel("stringWithUTF8String:"), (nint)p);
        }
    }

    public static string? FromNSString(nint nsString) =>
        nsString == 0 ? null : Marshal.PtrToStringUTF8(Send(nsString, Sel("UTF8String")));

    // ---- CoreFoundation

    public const uint kCFStringEncodingUTF8 = 0x08000100;

    [LibraryImport(CF)] public static partial void CFRelease(nint cf);
    [LibraryImport(CF)] public static partial nint CFRetain(nint cf);
    [LibraryImport(CF)] public static partial nint CFStringCreateWithCString(nint allocator, byte* text, uint encoding);
    [LibraryImport(CF)][return: MarshalAs(UnmanagedType.U1)] public static partial bool CFStringGetCString(nint text, byte* buffer, nint size, uint encoding);
    [LibraryImport(CF)] public static partial nint CFArrayGetCount(nint array);
    [LibraryImport(CF)] public static partial nint CFLocaleCopyPreferredLanguages();
    [LibraryImport(CF)] public static partial nint CFArrayGetValueAtIndex(nint array, nint index);
    [LibraryImport(CF)] public static partial nint CFDictionaryGetValue(nint dict, nint key);
    [LibraryImport(CF)][return: MarshalAs(UnmanagedType.U1)] public static partial bool CFNumberGetValue(nint number, int type, void* value);
    [LibraryImport(CF)] public static partial nint CFRunLoopGetCurrent();
    [LibraryImport(CF)] public static partial int CFRunLoopRunInMode(nint mode, double seconds, byte returnAfterSourceHandled);
    [LibraryImport(CF)] public static partial void CFRunLoopStop(nint loop);
    [LibraryImport(CF)] public static partial void CFRunLoopAddSource(nint loop, nint source, nint mode);
    [LibraryImport(CF)] public static partial void CFRunLoopRemoveSource(nint loop, nint source, nint mode);
    [LibraryImport(CF)] public static partial void CFMachPortInvalidate(nint port);
    [LibraryImport(CF)] public static partial nint CFMachPortCreateRunLoopSource(nint allocator, nint port, nint order);

    public static nint CFString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value + "\0");
        fixed (byte* p = bytes)
        {
            return CFStringCreateWithCString(0, p, kCFStringEncodingUTF8);
        }
    }

    public static string? FromCFString(nint text)
    {
        if (text == 0)
        {
            return null;
        }

        var buffer = stackalloc byte[1024];
        return CFStringGetCString(text, buffer, 1024, kCFStringEncodingUTF8) ? Marshal.PtrToStringUTF8((nint)buffer) : null;
    }

    public static nint CommonModes => CFConstant("kCFRunLoopCommonModes");

    public static nint DefaultMode => CFConstant("kCFRunLoopDefaultMode");

    private static nint CFConstant(string name) => *(nint*)NativeLibrary.GetExport(NativeLibrary.Load(CF), name);

    // ---- Main-thread dispatch (AppKit objects must be touched on the main thread)

    [LibraryImport(LibSystem)] private static partial void dispatch_async_f(nint queue, nint context, delegate* unmanaged<nint, void> work);

    private static nint MainQueue => NativeLibrary.GetExport(NativeLibrary.Load(LibSystem), "_dispatch_main_q");

    public static void OnMainThread(Action action)
    {
        var handle = GCHandle.Alloc(action);
        dispatch_async_f(MainQueue, GCHandle.ToIntPtr(handle), &RunAction);
    }

    [UnmanagedCallersOnly]
    private static void RunAction(nint context)
    {
        var handle = GCHandle.FromIntPtr(context);
        try
        {
            ((Action)handle.Target!)();
        }
        catch (Exception ex)
        {
            Core.Diagnostics.Log.Error("macOS", "Main-thread action failed", ex);
        }
        finally
        {
            handle.Free();
        }
    }
}