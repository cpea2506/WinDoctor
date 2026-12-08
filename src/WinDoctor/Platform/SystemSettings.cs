namespace WinDoctor.Platform;

/// <summary>
/// Opens pages of the Windows Settings app.
/// </summary>
public static class SystemSettings
{
    public static void OpenStartupApps() => _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps"));

    public static void OpenPrivacy() => _ = Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy"));
}
