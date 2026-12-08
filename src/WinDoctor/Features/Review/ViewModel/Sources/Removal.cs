using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;
using WinDoctor.Core.Platform;

namespace WinDoctor.Features.Review;

/// <summary>
/// Shared by the sources that free space: turns a removal outcome into the message and records it for the Overview chart.
/// </summary>
internal static class Removal
{
    /// <summary>
    /// Sends the items to the Recycle Bin through the given guard (which returns a rejection reason or null).
    /// </summary>
    public static async Task<ReviewResult> RecycleAsync(
        string title, IEnumerable<ReviewRow> rows, Func<string, string?> guard, CancellationToken ct, IEnumerable<string>? extraNotes = null) =>
        Describe(title, await Cleaner.RecycleAsync(rows.Where(r => r.Path is not null).Select(r => (r.Path!, r.Bytes)), guard, ct), permanent: false, extraNotes);

    public static ReviewResult Describe(string title, CleanOutcome outcome, bool permanent, IEnumerable<string>? extraNotes = null)
    {
        // Real history for the Overview chart: only what was actually removed.
        CleanHistory.Add(new CleanEntry(DateTime.UtcNow, outcome.FreedBytes, outcome.Removed, title));

        var verb = permanent ? Strings.Get("Review_cleaned", "Cleaned") : Strings.Get("S_e0887c7ba8", "Moved to Recycle Bin:");
        var message = Strings.F("S_d24eaa9dbc", "{0} {1} ({2} item(s)).", verb, FileSize.Format(outcome.FreedBytes), outcome.Removed);
        var notes = outcome.Notes.Concat(extraNotes ?? []).ToList();

        if (notes.Count > 0)
        {
            message += " " + string.Join(" ", notes.Take(2));
        }

        return new ReviewResult(message, outcome.Failed > 0 || outcome.AdminDeclined ? NoticeLevel.Warning : NoticeLevel.Success);
    }

    /// <summary>
    /// The user-profile guard used for personal files: at least two levels under the profile, never AppData, never a link.
    /// </summary>
    public static string? UserFileGuard(string path) => DeletionGuard.RejectUserFile(path, KnownFolders.UserProfile);
}
