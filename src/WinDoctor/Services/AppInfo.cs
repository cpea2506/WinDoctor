using System.Reflection;

namespace WinDoctor.Services;

/// <summary>
/// Information about the running app.
/// </summary>
public static class AppInfo
{
    /// <summary>
    /// The app version.
    /// </summary>
    public static Version Version { get; } = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0, 0);

    /// <summary>
    /// The app version as major.minor.build text.
    /// </summary>
    public static string VersionText => $"{Version.Major}.{Version.Minor}.{Math.Max(Version.Build, 0)}";
}
