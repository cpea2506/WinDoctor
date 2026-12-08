using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Platform;

namespace WinDoctor.Features.Review;

/// <summary>
/// Items in Downloads nobody has touched for a while. They go to the Recycle Bin.
/// </summary>
public sealed class DownloadsSource : IReviewSource
{
    /// <inheritdoc/>
    public string Title => Strings.Get("S_a862c2b21b", "Downloads");

    /// <inheritdoc/>
    public string Description => Strings.F("S_31aa132fa1", "Items in Downloads that you have not touched for {0} days. They go to the Recycle Bin, so you can restore them.", DownloadsAudit.StaleDays);

    /// <inheritdoc/>
    public string ActionText => Strings.Get("S_9176708b1e", "Move to Recycle Bin");

    /// <inheritdoc/>
    public string EmptyTitle => Strings.Get("S_bb57e0ee9c", "Downloads is tidy");

    /// <inheritdoc/>
    public string EmptyMessage => Strings.Get("S_23f6ce793f", "Nothing in Downloads has gone untouched long enough to suggest.");

    /// <inheritdoc/>
    public Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var now = DateTime.UtcNow;
        var rows = DownloadsAudit.Scan(KnownFolders.Downloads, now).Select(d => new ReviewRow
        {
            Title = d.Name,
            Detail = Strings.F("S_4630c36deb", "{0}, last used {1} days ago", d.Kind, d.AgeDays(now)),
            Bytes = d.Bytes,
            Path = d.Path,
            Payload = d,
        }).ToList();

        return new ReviewScan(rows);
    }, ct);

    /// <inheritdoc/>
    public string Summarize(ReviewScan scan) => ReviewTexts.SpaceSummary(scan);

    /// <inheritdoc/>
    public string ConfirmBody(int count, long bytes) => ReviewTexts.RecycleConfirm(count, bytes, permanent: false);

    /// <inheritdoc/>
    public bool ShowsSize => true;

    /// <inheritdoc/>
    public Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) =>
        Removal.RecycleAsync(Title, chosen, Removal.UserFileGuard, ct);
}

/// <summary>
/// Big files nobody has opened for a long time, in your personal folders (and any folder dropped on the page).
/// </summary>
public sealed class LargeOldSource : IReviewSource, IDropTargetSource
{
    private readonly List<string> _extraRoots = [];

    /// <inheritdoc/>
    public string Title => Strings.Get("S_9c6b5bc8fb", "Large and old");

    /// <inheritdoc/>
    public string Description => Strings.F("S_19d190d99f", "Files over {0} MB in your personal folders, untouched for {1} days. They go to the Recycle Bin.", LargeOldFiles.MinBytes / (1024 * 1024), LargeOldFiles.MinAgeDays);

    /// <inheritdoc/>
    public string ActionText => Strings.Get("S_9176708b1e", "Move to Recycle Bin");

    /// <inheritdoc/>
    public string EmptyTitle => Strings.Get("S_6f1f9b4fa2", "No large old files");

    /// <inheritdoc/>
    public string EmptyMessage => Strings.Get("S_e0a7cc4b95", "No big files have sat untouched in your personal folders.");
    
    /// <summary>
    /// Adds a folder to the roots that are scanned.
    /// </summary>
    public bool AddRoot(string folder)
    {
        if (!Directory.Exists(folder) || _extraRoots.Contains(folder, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        _extraRoots.Add(folder);

        return true;
    }

    /// <inheritdoc/>
    public Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var now = DateTime.UtcNow;
        var roots = KnownFolders.PersonalFolders().Concat(_extraRoots).Distinct(StringComparer.OrdinalIgnoreCase);
        var rows = LargeOldFiles.Scan(roots, now, ct: ct).Select(f => new ReviewRow
        {
            Title = f.Name,
            Detail = Strings.F("S_32ab66fdf7", "{0} · untouched {1} days", f.Path, (int)(now - f.ModifiedUtc).TotalDays),
            Bytes = f.Bytes,
            Path = f.Path,
            Payload = f,
        }).ToList();

        return new ReviewScan(rows);
    }, ct);

    /// <inheritdoc/>
    public string Summarize(ReviewScan scan) => ReviewTexts.SpaceSummary(scan);

    /// <inheritdoc/>
    public string ConfirmBody(int count, long bytes) => ReviewTexts.RecycleConfirm(count, bytes, permanent: false);

    /// <inheritdoc/>
    public bool ShowsSize => true;

    /// <inheritdoc/>
    public Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) =>
        Removal.RecycleAsync(Title, chosen, Removal.UserFileGuard, ct);
}

/// <summary>
/// App data folders with no matching installed app. A best guess, so every folder is shown and checked before it goes to the Recycle Bin.
/// </summary>
public sealed class LeftoversSource : IReviewSource
{
    /// <inheritdoc/>
    public string Title => Strings.Get("S_79dfeb52ec", "Leftovers");

    /// <inheritdoc/>
    public string Description => Strings.F("S_bb2ba641cc", "App data folders with no matching installed app, untouched for {0} days. This is a best guess, so check each one. They go to the Recycle Bin.", LeftoverFinder.MinAgeDays);

    /// <inheritdoc/>
    public string ActionText => Strings.Get("S_9176708b1e", "Move to Recycle Bin");

    /// <inheritdoc/>
    public string EmptyTitle => Strings.Get("S_5e90064fab", "No leftovers found");

    /// <inheritdoc/>
    public string EmptyMessage => Strings.Get("S_a1b01ad97a", "Every app data folder matches an installed app or is too recent to flag.");

    /// <inheritdoc/>
    public Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var now = DateTime.UtcNow;
        var rows = LeftoverFinder.Scan(now, ct: ct).Select(l => new ReviewRow
        {
            Title = l.Name,
            Detail = Strings.F("S_59b0a6fcbf", "{0} · last changed {1} days ago", l.Path, (int)(now - l.LastWriteUtc).TotalDays),
            Bytes = l.Bytes,
            Path = l.Path,
            Payload = l,
        }).ToList();

        return new ReviewScan(rows);
    }, ct);

    /// <inheritdoc/>
    public string Summarize(ReviewScan scan) => ReviewTexts.SpaceSummary(scan);

    /// <inheritdoc/>
    public string ConfirmBody(int count, long bytes) => ReviewTexts.RecycleConfirm(count, bytes, permanent: false);

    /// <inheritdoc/>
    public bool ShowsSize => true;

    /// <inheritdoc/>
    public Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct) =>
        Removal.RecycleAsync(Title, chosen, p => DeletionGuard.RejectLeftover(p, LeftoverFinder.Roots()), ct);
}
