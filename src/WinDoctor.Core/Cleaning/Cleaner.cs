using Microsoft.VisualBasic.FileIO;
using WinDoctor.Core.Platform;

namespace WinDoctor.Core.Cleaning;

/// <summary>
/// The result of a cleaning run.
/// </summary>
/// <param name="FreedBytes">The space freed.</param>
/// <param name="Removed">How many items were removed.</param>
/// <param name="Failed">How many items could not be removed.</param>
/// <param name="AdminDeclined">Whether the user declined the administrator prompt.</param>
/// <param name="Notes">Messages about the run.</param>
public sealed record CleanOutcome(long FreedBytes, int Removed, int Failed, bool AdminDeclined, IReadOnlyList<string> Notes);

/// <summary>
/// Removes the files found by a cleaning scan.
/// </summary>
public static class Cleaner
{
    /// <summary>
    /// Permanently removes cache entries (safe: they are rebuilt). Every path is checked by <see cref="DeletionGuard"/> first.
    /// </summary>
    public static async Task<CleanOutcome> CleanAsync(IEnumerable<CleanCandidate> selected, CancellationToken ct = default)
    {
        var notes = new List<string>();
        var attempted = new List<ChildEntry>();
        var adminPaths = new List<string>();
        var declined = false;

        foreach (var c in selected.Where(c => c.SkipReason is null))
        {
            foreach (var child in c.Children)
            {
                if (DeletionGuard.RejectCacheEntry(child.Path, c.Target.Roots) is { } why)
                {
                    notes.Add($"{Path.GetFileName(child.Path)}: {why}");
                    continue;
                }

                attempted.Add(child);

                if (c.Target.RequiresAdmin)
                {
                    adminPaths.Add(child.Path);
                }
                else
                {
                    await Task.Run(() => DeleteTree(child.Path), ct).ConfigureAwait(false);
                }
            }
        }

        if (adminPaths.Count > 0)
        {
            var list = string.Join(",", adminPaths.Select(Elevation.Quote));
            var script = $"$ErrorActionPreference='SilentlyContinue'; foreach($p in @({list})){{ Remove-Item -LiteralPath $p -Recurse -Force }}";

            if (await Elevation.RunPowerShellAsync(script, ct).ConfigureAwait(false) == Elevation.Result.Declined)
            {
                declined = true;
                notes.Add("Administrator approval was declined, so system cleanups were skipped.");
            }
        }

        // Measure what really went away; files in use stay and are counted as failures.
        long freed = 0; int removed = 0, failed = 0;

        foreach (var a in attempted)
        {
            var gone = !File.Exists(a.Path) && !Directory.Exists(a.Path);

            if (gone)
            {
                freed += a.Bytes;
                removed++;
            }
            else
            {
                failed++;
            }
        }

        if (failed > 0)
        {
            notes.Add($"{failed} item(s) are in use and were left in place.");
        }

        return new CleanOutcome(freed, removed, failed, declined, notes);
    }

    /// <summary>
    /// Sends files or folders to the Recycle Bin (undoable). Guarded to the user profile.
    /// </summary>
    public static Task<CleanOutcome> RecycleAsync(IEnumerable<(string Path, long Bytes)> items, string userProfile, CancellationToken ct = default) =>
        RecycleAsync(items, p => DeletionGuard.RejectUserFile(p, userProfile), ct);

    /// <summary>
    /// Recycles items that the supplied guard accepts (it returns a rejection reason or null).
    /// </summary>
    public static Task<CleanOutcome> RecycleAsync(IEnumerable<(string Path, long Bytes)> items, Func<string, string?> guard, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(guard);

        return Task.Run(() =>
        {
            var notes = new List<string>();
            long freed = 0; int removed = 0, failed = 0;

            foreach (var (path, bytes) in items)
            {
                ct.ThrowIfCancellationRequested();

                if (guard(path) is { } why)
                {
                    failed++; notes.Add($"{Path.GetFileName(path)}: {why}");
                    continue;
                }

                try
                {
                    if (Directory.Exists(path))
                    {
                        FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    }
                    else
                    {
                        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    }

                    freed += bytes; removed++;
                }
                catch (Exception ex)
                {
                    failed++; notes.Add($"{Path.GetFileName(path)}: {ex.Message}");
                }
            }

            return new CleanOutcome(freed, removed, failed, false, notes);
        }, ct);
    }

    internal static void DeleteTree(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                Unlock(path);
                File.Delete(path);

                return;
            }

            if (!Directory.Exists(path))
            {
                return;
            }

            foreach (var f in Directory.EnumerateFiles(path, "*", FileSize.Recursive))
            {
                try
                {
                    Unlock(f);
                    File.Delete(f);
                }
                catch
                {
                }
            }

            Directory.Delete(path, true);
        }
        catch
        {
            /* in use or denied: reported as left in place */
        }
    }

    private static void Unlock(string f) => File.SetAttributes(f, FileAttributes.Normal);
}
