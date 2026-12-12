using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.MacOS.Native;

/// <summary>
/// Frees the temporary Objective-C objects made while it's open. Only the main thread has a pool of
/// its own, so code that runs repeatedly on other threads would leak them without this.
/// </summary>
[SupportedOSPlatform("macos")]
internal readonly ref partial struct AutoreleasePool
{
    private const string Lib = "/usr/lib/libobjc.A.dylib";
    private readonly nint _pool;

    public AutoreleasePool() => _pool = objc_autoreleasePoolPush();

    public void Dispose() => objc_autoreleasePoolPop(_pool);

    [LibraryImport(Lib)] private static partial nint objc_autoreleasePoolPush();
    [LibraryImport(Lib)] private static partial void objc_autoreleasePoolPop(nint pool);
}