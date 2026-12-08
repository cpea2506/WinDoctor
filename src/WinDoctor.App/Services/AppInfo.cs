using System.Reflection;

namespace WinDoctor.App.Services;

public static class AppInfo
{
    public static Version Version { get; } = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0, 0);

    public static string VersionText => $"{Version.Major}.{Version.Minor}.{Math.Max(Version.Build, 0)}";
}
