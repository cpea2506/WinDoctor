using WinDoctor.Core.Models;

namespace WinDoctor.Features.Review;

/// <summary>
/// What a scan found: the rows, and a problem to show instead of "all clear" when the source could not look (for example winget is missing).
/// </summary>
public sealed record ReviewScan(IReadOnlyList<ReviewRow> Rows, string? Problem = null);

/// <summary>
/// What happened after the user pressed the action button.
/// </summary>
public sealed record ReviewResult(string Message, NoticeLevel Level, bool Rescan = true);

/// <summary>
/// One kind of review list: how it scans, how its ticked rows are removed (or updated, or disabled), and its texts.
/// The shared <see cref="ReviewModel"/> owns selection, busy state and confirmation; a source owns what is specific to its data.
/// Optional abilities are separate interfaces (<see cref="IDropTargetSource"/>, <see cref="ISecondaryActionSource"/>), not a base class.
/// </summary>
public interface IReviewSource
{
    /// <summary>
    /// The page title.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// The text under the page title.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// The label of the primary action button.
    /// </summary>
    string ActionText { get; }

    /// <summary>
    /// The headline shown when a scan finds nothing.
    /// </summary>
    string EmptyTitle { get; }

    /// <summary>
    /// The explanation shown when a scan finds nothing.
    /// </summary>
    string EmptyMessage { get; }

    /// <summary>
    /// Whether the selection line shows a size total (updates have none).
    /// </summary>
    bool ShowsSize { get; }

    /// <summary>
    /// Looks for rows to review.
    /// </summary>
    Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct);

    /// <summary>
    /// The primary action on the ticked rows. Runs with the model busy; report progress through <paramref name="progress"/>.
    /// </summary>
    Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct);

    /// <summary>
    /// The line under the title after a scan.
    /// </summary>
    string Summarize(ReviewScan scan);

    /// <summary>
    /// What the confirmation dialog says about the ticked rows.
    /// </summary>
    string ConfirmBody(int count, long bytes);
}

/// <summary>
/// A source whose scan can include a folder the user drops on the page.
/// </summary>
public interface IDropTargetSource
{
    /// <summary>
    /// Adds a dropped folder to the scan. Returns false when it cannot be added (missing, or already there).
    /// </summary>
    bool AddRoot(string folder);
}

/// <summary>
/// A source with a second button next to the primary action (the audit list has Re-enable).
/// </summary>
public interface ISecondaryActionSource
{
    /// <summary>
    /// The label of the secondary button.
    /// </summary>
    string SecondaryText { get; }

    /// <summary>
    /// The secondary action on the ticked rows.
    /// </summary>
    Task<ReviewResult> SecondaryAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct);
}

/// <summary>
/// What a delete action will do, worked out before the confirmation: the rows it is allowed to act on and what to tell the user.
/// </summary>
/// <param name="Rows">The ticked rows the action is allowed to delete.</param>
/// <param name="ConfirmBody">The confirmation text, naming what will be deleted.</param>
/// <param name="Refusal">Set when nothing can be deleted: the message to show instead of the confirmation.</param>
public sealed record DeletePlan(IReadOnlyList<ReviewRow> Rows, string ConfirmBody, string? Refusal = null);

/// <summary>
/// A source that can delete rows for good (after a backup), beyond its primary action.
/// </summary>
public interface IDeleteActionSource
{
    /// <summary>
    /// The label of the delete button.
    /// </summary>
    string DeleteText { get; }

    /// <summary>
    /// Works out which ticked rows may be deleted and what the confirmation says.
    /// </summary>
    DeletePlan PrepareDelete(IReadOnlyList<ReviewRow> chosen);

    /// <summary>
    /// Deletes the rows from the plan.
    /// </summary>
    Task<ReviewResult> DeleteAsync(IReadOnlyList<ReviewRow> rows, IProgress<string> progress, CancellationToken ct);
}

/// <summary>
/// A source that can put back what an earlier delete removed.
/// </summary>
public interface IRestoreActionSource
{
    /// <summary>
    /// The label of the restore button.
    /// </summary>
    string RestoreText { get; }

    /// <summary>
    /// What the confirmation says about restoring the ticked rows.
    /// </summary>
    string RestoreConfirmBody(int count);

    /// <summary>
    /// Restores the ticked rows that were removed earlier.
    /// </summary>
    Task<ReviewResult> RestoreAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct);
}

/// <summary>
/// Texts shared by several sources, kept as static helpers instead of inherited defaults.
/// </summary>
public static class ReviewTexts
{
    /// <summary>
    /// "N can be freed across M items", or the all-clear line when nothing was found.
    /// </summary>
    public static string SpaceSummary(ReviewScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var rows = scan.Rows;

        if (rows.Count == 0)
        {
            return AllClear();
        }

        var total = rows.Where(r => r.IsEnabled).Sum(r => r.Bytes);

        return Strings.F("S_cc632a80bd", "{0} can be freed across {1} item(s).", WinDoctor.Core.Cleaning.FileSize.Format(total), rows.Count(r => r.IsEnabled));
    }

    /// <summary>
    /// The line shown when there is nothing to review.
    /// </summary>
    public static string AllClear() => Strings.Get("S_ba3d48080c", "Nothing to review. All clear.");

    /// <summary>
    /// The confirmation text for removing files: permanent for caches, Recycle Bin for personal files.
    /// </summary>
    public static string RecycleConfirm(int count, long bytes, bool permanent)
    {
        var what = permanent
            ? Strings.Get("S_dbcf575531", "These files are deleted permanently. Apps and Windows rebuild them when needed.")
            : Strings.Get("S_5e398859e9", "They are moved to the Recycle Bin, so you can restore them.");

        return Strings.F("S_4491fdcf88", "{0} item(s), {1}.\n{2}", count, WinDoctor.Core.Cleaning.FileSize.Format(bytes), what);
    }
}