using WinDoctor.Core.Apps;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.App.Features.Apps;

public sealed class AppRow(InstalledApp app)
{
    public InstalledApp App { get; } = app;
    public string Name => App.Name;
    public string Detail { get; } = string.Join(" · ", new[] { app.Publisher, app.Version }.Where(s => s.Length > 0));
    public string SizeText => App.SizeBytes > 0 ? FileSize.Format(App.SizeBytes) : Strings.Get("S_6dd72cb1ae", "Size unknown");
    public string UninstallLabel => Strings.F("S_2a41b22854", "Uninstall {0}", App.Name);
}
