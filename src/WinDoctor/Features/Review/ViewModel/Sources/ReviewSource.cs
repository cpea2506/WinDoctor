using WinDoctor.Core.Models;

namespace WinDoctor.Features.Review;

/// <summary>
/// What a scan found: the rows, and a problem to show instead of "all clear" when the source could not look (for example winget is missing).
/// </summary>
public sealed record ReviewScan(List<ReviewRow> Rows, string? Problem = null);

/// <summary>
/// What happened after the user pressed the action button.
/// </summary>
public sealed record ReviewResult(string Message, NoticeLevel Level, bool Rescan = true);

/// <summary>
/// One kind of review list: how it scans, how its ticked rows are removed (or updated, or disabled), and its texts.
/// The shared <see cref="ReviewModel"/> owns selection, busy state and confirmation; a source owns what is specific to its data.
/// </summary>
public abstract class ReviewSource
{
    public abstract string Title { get; }
    public abstract string Description { get; }
    public abstract string ActionText { get; }
    public abstract string EmptyTitle { get; }
    public abstract string EmptyMessage { get; }

    /// <summary>
    /// True when removal deletes permanently (caches); false when items go to the Recycle Bin or are not deleted at all.
    /// </summary>
    public virtual bool IsPermanent => false;

    /// <summary>
    /// Whether the selection line shows a size total (updates have none).
    /// </summary>
    public virtual bool ShowsSize => true;

    /// <summary>
    /// Optional second action; empty when the source has none.
    /// </summary>
    public virtual string SecondaryText => "";

    /// <summary>
    /// Folders can be dropped on the page for sources that scan files.
    /// </summary>
    public virtual bool AcceptsDrops => false;

    public abstract Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct);

    /// <summary>
    /// The primary action on the ticked rows. Runs with the model busy; report progress through <paramref name="progress"/>.
    /// </summary>
    public abstract Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress);

    /// <summary>
    /// The second action (only the audit source has one).
    /// </summary>
    public virtual Task<ReviewResult> SecondaryAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress) =>
        throw new NotSupportedException();

    /// <summary>
    /// The line under the title after a scan.
    /// </summary>
    public virtual string Summarize(ReviewScan scan)
    {
        var rows = scan.Rows;

        if (rows.Count == 0)
        {
            return Strings.Get("S_ba3d48080c", "Nothing to review. All clear.");
        }

        var total = rows.Where(r => r.IsEnabled).Sum(r => r.Bytes);

        return Strings.F("S_cc632a80bd", "{0} can be freed across {1} item(s).", WinDoctor.Core.Cleaning.FileSize.Format(total), rows.Count(r => r.IsEnabled));
    }

    /// <summary>
    /// What the confirmation dialog says about the ticked rows.
    /// </summary>
    public virtual string ConfirmBody(int count, long bytes)
    {
        var what = IsPermanent
            ? Strings.Get("S_dbcf575531", "These files are deleted permanently. Apps and Windows rebuild them when needed.")
            : Strings.Get("S_5e398859e9", "They are moved to the Recycle Bin, so you can restore them.");

        return Strings.F("S_4491fdcf88", "{0} item(s), {1}.\n{2}", count, WinDoctor.Core.Cleaning.FileSize.Format(bytes), what);
    }

    /// <summary>
    /// Adds a dropped folder to the scan. Only sources that accept drops do anything.
    /// </summary>
    public virtual bool AddRoot(string folder) => false;

    protected static string FailedText(Exception ex) => Strings.F("S_e2ace6b4d0", "Could not finish: {0}", ex.Message);
}
