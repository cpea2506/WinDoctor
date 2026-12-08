using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Duplicates;
using WinDoctor.Core.Platform;

namespace WinDoctor.Features.Review;

/// <summary>
/// Identical files. The oldest copy of each set is kept and not listed; whatever is ticked, one copy always stays.
/// </summary>
public sealed class DuplicatesSource : IReviewSource, IDropTargetSource
{
    private readonly List<string> _extraRoots = [];
    private IReadOnlyList<DuplicateSet> _sets = [];

    /// <summary>
    /// The page title.
    /// </summary>
    public string Title => Strings.Get("S_889a9cca7b", "Duplicates");

    /// <summary>
    /// The page description.
    /// </summary>
    public string Description => Strings.F("S_bb47592474", "Identical files in your personal folders (at least {0} KB). The oldest copy of each is kept and not listed. Program and package folders (node_modules, .git, PowerShell modules, build output) are skipped. Ticked copies go to the Recycle Bin, so you can restore them.", DuplicateFinder.DefaultMinBytes / 1024);

    /// <summary>
    /// The text of the main action button.
    /// </summary>
    public string ActionText => Strings.Get("S_9176708b1e", "Move to Recycle Bin");

    /// <summary>
    /// The title shown when no duplicates were found.
    /// </summary>
    public string EmptyTitle => Strings.Get("S_9ca6c2899f", "No duplicates found");

    /// <summary>
    /// The message shown when no duplicates were found.
    /// </summary>
    public string EmptyMessage => Strings.Get("S_4b9794fc01", "No two files in your personal folders have identical content.");
    
    /// <summary>
    /// Adds a folder to scan and returns whether it was added.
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

    /// <summary>
    /// Scans the folders for identical files.
    /// </summary>
    public Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct) => Task.Run(() =>
    {
        var scan = DuplicateFinder.Find(KnownFolders.PersonalFolders().Concat(_extraRoots), DuplicateFinder.DefaultMinBytes, progress, ct);
        _sets = scan.Sets;
        var rows = scan.Sets.SelectMany(s => s.Extras.Select(f => new ReviewRow
        {
            Title = Path.GetFileName(f.Path),
            Detail = Strings.F("S_7d0340d63c", "{0} · same as {1}", f.Path, s.Keeper.Path),
            Bytes = f.Bytes,
            Path = f.Path,
            Payload = f,
        })).ToList();

        return new ReviewScan(rows);
    }, ct);

    /// <summary>
    /// Returns a one-line summary of the scan.
    /// </summary>
    public string Summarize(ReviewScan scan) => ReviewTexts.SpaceSummary(scan);

    /// <summary>
    /// Returns the text of the confirmation prompt.
    /// </summary>
    public string ConfirmBody(int count, long bytes) => ReviewTexts.RecycleConfirm(count, bytes, permanent: false);

    /// <summary>
    /// Whether sizes are shown for the rows.
    /// </summary>
    public bool ShowsSize => true;

    /// <summary>
    /// Moves the chosen files to the Recycle Bin.
    /// </summary>
    public Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct)
    {
        // Whatever the user ticked, one copy of every set stays.
        var (allowed, notes) = DuplicateFinder.EnforceKeeper(_sets, chosen.Select(r => r.Path!));
        var allowedSet = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);

        return Removal.RecycleAsync(Title, chosen.Where(r => allowedSet.Contains(r.Path!)), Removal.UserFileGuard, ct, notes);
    }
}
