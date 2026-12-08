namespace WinDoctor.Platform;

/// <summary>
/// Opens pages of the Windows Settings app.
/// </summary>
public static class SystemSettings
{
    /// <summary>
    /// Opens the Startup apps page of Windows Settings.
    /// </summary>
    public static void OpenStartupApps() => _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps"));

    /// <summary>
    /// Opens the Privacy page of Windows Settings.
    /// </summary>
    public static void OpenPrivacy() => _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy"));
}
