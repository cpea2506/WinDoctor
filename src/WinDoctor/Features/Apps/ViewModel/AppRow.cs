using WinDoctor.Core.Apps;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.Features.Apps;

/// <summary>
/// One installed app, shaped for binding.
/// </summary>
public sealed class AppRow(InstalledApp app)
{
    /// <summary>
    /// The installed app this row shows.
    /// </summary>
    public InstalledApp App { get; } = app;

    /// <summary>
    /// The app's name.
    /// </summary>
    public string Name => App.Name;

    /// <summary>
    /// The publisher and version.
    /// </summary>
    public string Detail { get; } = string.Join(" · ", new[] { app.Publisher, app.Version }.Where(s => s.Length > 0));

    /// <summary>
    /// The app's size, or a note that it is unknown.
    /// </summary>
    public string SizeText => App.SizeBytes > 0 ? FileSize.Format(App.SizeBytes) : Strings.Get("S_6dd72cb1ae", "Size unknown");

    /// <summary>
    /// The accessible label of the uninstall button.
    /// </summary>
    public string UninstallLabel => Strings.F("S_2a41b22854", "Uninstall {0}", App.Name);
}
