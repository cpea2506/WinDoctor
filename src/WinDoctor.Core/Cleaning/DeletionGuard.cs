namespace WinDoctor.Core.Cleaning;

/// <summary>
/// Last line of defence: every delete or recycle passes through here. Returns a rejection reason, or null when allowed.
/// </summary>
public static class DeletionGuard
{
    private static readonly StringComparison Cmp = StringComparison.OrdinalIgnoreCase;

    /// <summary>
    /// A cache entry must be a strict descendant of one of the target's roots, and must not be a link.
    /// </summary>
    public static string? RejectCacheEntry(string path, IReadOnlyList<string> allowedRoots)
    {
        string full;

        try
        {
            full = Path.GetFullPath(path);
        }
        catch
        {
            return "Invalid path.";
        }

        var inside = allowedRoots.Any(r =>
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(r)) + Path.DirectorySeparatorChar;

            return full.Length > root.Length && full.StartsWith(root, Cmp);
        });

        if (!inside)
        {
            return "Outside the folders this cleanup is allowed to touch.";
        }

        return IsLink(full) ? "Links are never followed or deleted." : null;
    }

    /// <summary>
    /// A user file must live at least two levels under the profile (never a known folder itself), outside AppData.
    /// </summary>
    public static string? RejectUserFile(string path, string userProfile)
    {
        string full, profile;

        try
        {
            full = Path.GetFullPath(path);
            profile = Path.TrimEndingDirectorySeparator(Path.GetFullPath(userProfile));
        }
        catch
        {
            return "Invalid path.";
        }

        if (!full.StartsWith(profile + Path.DirectorySeparatorChar, Cmp))
        {
            return "Not inside your user profile.";
        }

        var parts = full[(profile.Length + 1)..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2)
        {
            return "Top-level profile folders cannot be removed.";
        }

        if (parts[0].Equals("AppData", Cmp))
        {
            return "Application data is not handled here.";
        }

        if (!File.Exists(full) && !Directory.Exists(full))
        {
            return "Item no longer exists.";
        }

        return IsLink(full) ? "Links are never followed or deleted." : null;
    }

    /// <summary>
    /// A leftover must be a direct child of an app-data root (Roaming, Local, ProgramData) and not a protected system folder.
    /// </summary>
    public static string? RejectLeftover(string path, IReadOnlyList<string> roots)
    {
        string full;

        try
        {
            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch
        {
            return "Invalid path.";
        }

        var parent = Path.GetDirectoryName(full);
        var direct = parent is not null && roots.Any(r =>
            string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(r)), parent, Cmp));

        if (!direct)
        {
            return "Only top-level app data folders can be removed here.";
        }

        if (Leftovers.LeftoverFinder.IsProtected(Path.GetFileName(full)))
        {
            return "This is a protected system folder.";
        }

        if (!Directory.Exists(full))
        {
            return "Item no longer exists.";
        }

        return IsLink(full) ? "Links are never followed or deleted." : null;
    }

    /// <summary>
    /// Returns whether the path is a link such as a junction or symlink.
    /// </summary>
    public static bool IsLink(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        }
        catch
        {
            return false;
        }
    }
}
