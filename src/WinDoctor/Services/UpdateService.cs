using System.Diagnostics;
using WinDoctor.Core.Updates;

namespace WinDoctor.Services;

/// <summary>
/// Looks for a newer release on GitHub and remembers it so the window can offer it.
/// </summary>
public interface IUpdateService
{
    /// <summary>
    /// Raised when a newer release should be offered (message already formatted).
    /// </summary>
    event Action<ReleaseInfo, string>? UpdateAvailable;

    /// <summary>
    /// Automatic checks respect the daily limit and a dismissed version; manual ones always run. Returns null when the check failed.
    /// </summary>
    Task<ReleaseInfo?> CheckAsync(bool manual, CancellationToken ct = default);

    /// <summary>
    /// Opens the release page, only ever an https github.com URL.
    /// </summary>
    void OpenReleasePage();

    /// <summary>
    /// The user closed the bar: do not offer this version again.
    /// </summary>
    void Dismiss();
}

/// <summary>
/// Checks for new releases and tracks whether the user dismissed them.
/// </summary>
/// <param name="settings">The settings service used to store update state.</param>
public sealed class UpdateService(ISettingsService settings) : IUpdateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private ReleaseInfo? _pending;

    /// <summary>
    /// Raised when a newer release is found.
    /// </summary>
    public event Action<ReleaseInfo, string>? UpdateAvailable;

    /// <summary>
    /// Checks whether a newer release is available.
    /// </summary>
    public async Task<ReleaseInfo?> CheckAsync(bool manual, CancellationToken ct = default)
    {
        var s = settings.Current;

        if (!manual && !s.UpdateCheckDue(DateTime.UtcNow))
        {
            return null;
        }

        var release = await UpdateChecker.GetLatestAsync(Http, ct);

        if (release is not null) // a failed check (offline, no release yet) must not delay the next attempt by a day
        {
            settings.Update(s => s with { LastUpdateCheckUtc = DateTime.UtcNow });
        }

        if (release is not null && UpdateChecker.IsNewer(release.Version, AppInfo.Version) && (manual || release.Tag != s.DismissedUpdate))
        {
            _pending = release;
            UpdateAvailable?.Invoke(release, Strings.F("S_c8326f2cfc", "WinDoctor {0}.{1}.{2} is available. You have {3}.",
                release.Version.Major, release.Version.Minor, Math.Max(release.Version.Build, 0), AppInfo.VersionText));
        }

        return release;
    }

    /// <summary>
    /// Opens the release page in the default browser.
    /// </summary>
    public void OpenReleasePage()
    {
        if (_pending?.PageUrl is { Length: > 0 } url
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host == "github.com" || uri.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Dismisses the current update notice.
    /// </summary>
    public void Dismiss()
    {
        if (_pending is null)
        {
            return;
        }

        settings.Update(s => s with { DismissedUpdate = _pending.Tag });
    }
}
