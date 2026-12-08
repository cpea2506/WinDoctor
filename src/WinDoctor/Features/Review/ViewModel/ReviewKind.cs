namespace WinDoctor.Features.Review;

/// <summary>
/// The kinds of review list that share the review page.
/// </summary>
public enum ReviewKind
{
    /// <summary>
    /// Temporary and cache files that are safe to clean.
    /// </summary>
    Clean,

    /// <summary>
    /// Files in the Downloads folder.
    /// </summary>
    Downloads,

    /// <summary>
    /// Large files that have not been touched in a long time.
    /// </summary>
    LargeOld,

    /// <summary>
    /// App data folders left behind by removed apps.
    /// </summary>
    Leftovers,

    /// <summary>
    /// Developer tool caches and build data.
    /// </summary>
    Developer,

    /// <summary>
    /// Files with identical content.
    /// </summary>
    Duplicates,

    /// <summary>
    /// Browser caches.
    /// </summary>
    Browsers,

    /// <summary>
    /// Windows Update leftovers.
    /// </summary>
    Updates,

    /// <summary>
    /// Third-party scheduled tasks and services.
    /// </summary>
    Audit,
}
