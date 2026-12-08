using WinDoctor.Core.Cleaning;

namespace WinDoctor.Features.Review;

/// <summary>
/// Which group of cache locations a clean source covers.
/// </summary>
public enum TargetFlavor
{
    /// <summary>
    /// Temporary files and system caches.
    /// </summary>
    Clean,

    /// <summary>
    /// Package and build caches.
    /// </summary>
    Developer,

    /// <summary>
    /// Web browser caches.
    /// </summary>
    Browsers,
}

/// <summary>
/// Cache locations that apps rebuild (temp files, developer caches, browser caches). Removal deletes permanently, one guarded entry at a time.
/// </summary>
public sealed class TargetCleanSource(TargetFlavor flavor) : IReviewSource
{
    /// <inheritdoc/>
    public string Title => flavor switch
    {
        TargetFlavor.Developer => Strings.Get("S_eb5c1e6a20", "Developer data"),
        TargetFlavor.Browsers => Strings.Get("S_029b916890", "Browser cache"),
        _ => Strings.Get("S_fa893d87e1", "Clean"),
    };

    /// <inheritdoc/>
    public string Description => flavor switch
    {
        TargetFlavor.Developer => Strings.Get("S_05c6be1f56", "Package and build caches (NuGet, npm, pip, Gradle, Cargo, VS Code). Tools download them again when needed, so the next build is slower. Deleted permanently."),
        TargetFlavor.Browsers => Strings.Get("S_fb353a78c4", "Cached web content for Edge, Chrome, Brave and Firefox. Cookies, history, passwords and extensions are not touched. The browser must be closed. Deleted permanently; browsers rebuild it."),
        _ => Strings.Get("S_26410f9182", "Temporary files and caches that Windows and your apps rebuild when needed. These are deleted permanently."),
    };

    /// <inheritdoc/>
    public string ActionText => Strings.Get("S_43d8dd528e", "Clean selected");

    /// <inheritdoc/>
    public string EmptyTitle => flavor switch
    {
        TargetFlavor.Developer => Strings.Get("S_22496df956", "No developer caches found"),
        TargetFlavor.Browsers => Strings.Get("S_806992662d", "No browser caches found"),
        _ => Strings.Get("S_9012295c16", "Nothing to clean"),
    };

    /// <inheritdoc/>
    public string EmptyMessage => flavor switch
    {
        TargetFlavor.Developer => Strings.Get("S_85d79165b3", "None of the supported tools has a cache here, or they are already empty."),
        TargetFlavor.Browsers => Strings.Get("S_aed3c5d02c", "No supported browser profile was found, or the caches are already empty."),
        _ => Strings.Get("S_461b8cd5d0", "Temporary files and caches are already small. Scan again later."),
    };

    /// <inheritdoc/>
    public Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var profiles = flavor == TargetFlavor.Browsers
            ? BrowserCaches.FindProfiles(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))
            : [];
        var targets = flavor switch
        {
            TargetFlavor.Developer => CleanRules.DeveloperTargets(),
            TargetFlavor.Browsers => BrowserCaches.Targets(profiles),
            _ => CleanRules.Defaults(),
        };

        var rows = targets.Select(t =>
        {
            ct.ThrowIfCancellationRequested();
            progress.Report(Strings.F("S_944f377a2a", "Checking {0}…", t.Title));
            var c = CleanRules.Scan(t);
            var usable = c.SkipReason is null;
            var detail = flavor == TargetFlavor.Browsers
                ? (usable ? t.Description : $"{t.Description} {c.SkipReason}") + ExtensionText(profiles, t)
                : usable
                    ? $"{t.Description}{(t.RequiresAdmin ? Strings.Get("Review_needsAdmin", " (asks for administrator approval)") : "")}"
                    : $"{t.Description} {c.SkipReason}";

            return new ReviewRow { Title = t.Title, Detail = detail, Bytes = c.Bytes, IsEnabled = usable, Payload = c };
        }).Where(r => !r.IsEnabled || ((CleanCandidate)r.Payload!).Children.Count > 0).OrderByDescending(r => r.Bytes).ToList();

        return new ReviewScan(rows);
    }, ct);

    private static string ExtensionText(IReadOnlyList<BrowserProfile> profiles, CleanTarget t)
    {
        var mine = profiles.Where(p => t.Title.StartsWith(p.Browser, StringComparison.Ordinal)).ToList();
        var ext = mine.Sum(p => p.Extensions.Count);

        return ext > 0
            ? Strings.F("S_cf3d43c73b", " {0} extension(s) installed: {1}{2}.", ext, string.Join(", ", mine.SelectMany(p => p.Extensions).Take(6)), ext > 6 ? ", …" : "")
            : "";
    }

    /// <inheritdoc/>
    public string Summarize(ReviewScan scan) => ReviewTexts.SpaceSummary(scan);

    /// <inheritdoc/>
    public string ConfirmBody(int count, long bytes) => ReviewTexts.RecycleConfirm(count, bytes, permanent: true);

    /// <inheritdoc/>
    public bool ShowsSize => true;

    /// <inheritdoc/>
    public async Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) =>
        Removal.Describe(Title, await Cleaner.CleanAsync(chosen.Select(r => (CleanCandidate)r.Payload!), ct), permanent: true);
}
