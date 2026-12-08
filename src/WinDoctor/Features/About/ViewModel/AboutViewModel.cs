using System.Runtime.InteropServices;

namespace WinDoctor.Features.About;

/// <summary>
/// Text for the About page.
/// </summary>
public sealed class AboutViewModel
{
    /// <summary>
    /// The app version.
    /// </summary>
    public string VersionText => AppInfo.VersionText;

    /// <summary>
    /// The operating system description.
    /// </summary>
    public string OsText => RuntimeInformation.OSDescription;
}
