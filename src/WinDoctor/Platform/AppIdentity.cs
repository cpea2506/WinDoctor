using System.Runtime.InteropServices;

namespace WinDoctor.Platform;

/// <summary>
/// Whether the app runs with package identity (MSIX) or unpackaged. Identity-only APIs must check this first.
/// </summary>
public static class AppIdentity
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int length, char[]? name);

    private const int AppModelErrorNoPackage = 15700;

    /// <summary>
    /// Gets whether the app runs with package identity.
    /// </summary>
    public static bool IsPackaged { get; } = Detect();

    private static bool Detect()
    {
        try
        {
            var len = 0;

            return GetCurrentPackageFullName(ref len, null) != AppModelErrorNoPackage;
        }
        catch
        {
            return false;
        }
    }
}
