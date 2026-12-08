using System.Runtime.InteropServices;

namespace WinDoctor.Features.About;

public sealed class AboutViewModel
{
    public string VersionText => AppInfo.VersionText;
    public string OsText => RuntimeInformation.OSDescription;
}
