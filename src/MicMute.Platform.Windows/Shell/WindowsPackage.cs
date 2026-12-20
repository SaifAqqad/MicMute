using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MicMute.Platform.Windows.Shell;

/// <summary>
/// Package identity, which MicMute has only when it runs from its MSIX (the Microsoft Store build).
/// The setup, the portable zip and package-manager installs have none, so everything Store-specific
/// checks <see cref="IsPackaged"/> first and leaves those installs exactly as they were.
/// </summary>
[SupportedOSPlatform("windows")]
public static unsafe partial class WindowsPackage
{
    private const int ErrorInsufficientBuffer = 122;

    private static readonly Lazy<string?> Family = new(ReadFamilyName);

    /// <summary>The package family name, or null outside a package.</summary>
    public static string? FamilyName => Family.Value;

    public static bool IsPackaged => FamilyName is not null;

    /// <summary>
    /// The package's own data folder (LocalState). A packaged app's new files in AppData are redirected
    /// into a private copy that Explorer, editors and file watchers outside the package can't see;
    /// writes to this folder aren't, and Windows removes it when the app is uninstalled.
    /// </summary>
    public static string? DataDirectory => FamilyName is { } family
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", family, "LocalState")
        : null;

    /// <summary>MicMute's page in the Microsoft Store app, where its updates come from.</summary>
    public static string? StorePageUrl => FamilyName is { } family ? $"ms-windows-store://pdp/?PFN={family}" : null;

    private static string? ReadFamilyName()
    {
        uint length = 0;
        if (GetCurrentPackageFamilyName(ref length, null) != ErrorInsufficientBuffer || length == 0)
        {
            return null; // APPMODEL_ERROR_NO_PACKAGE outside a package
        }

        var buffer = stackalloc char[(int)length];
        return GetCurrentPackageFamilyName(ref length, buffer) == 0 ? new string(buffer, 0, (int)length - 1) : null;
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFamilyName(ref uint length, char* familyName);
}