namespace WinDoctor.Core.Downloads;

/// <summary>
/// A big file that has not been touched for a long time.
/// </summary>
/// <param name="Path">The full file path.</param>
/// <param name="Name">The file name.</param>
/// <param name="Bytes">The file size in bytes.</param>
/// <param name="ModifiedUtc">When the file was last modified, in UTC.</param>
public sealed record LargeFile(string Path, string Name, long Bytes, DateTime ModifiedUtc);

/// <summary>
/// Big files you have not touched in a long time, in your personal folders only.
/// </summary>
public static class LargeOldFiles
{
    /// <summary>
    /// Files smaller than this are ignored by default.
    /// </summary>
    public const long MinBytes = 100L * 1024 * 1024;

    /// <summary>
    /// Files modified more recently than this many days ago are ignored by default.
    /// </summary>
    public const int MinAgeDays = 180;

    /// <summary>
    /// The most files a scan returns.
    /// </summary>
    public const int MaxResults = 200;

    // Cloud placeholders are not on disk, so removing them frees nothing.
    private const FileAttributes CloudOnly = (FileAttributes)0x400000 | (FileAttributes)0x40000 | FileAttributes.Offline;

    /// <summary>
    /// Finds large, old files in the given folders, biggest first.
    /// </summary>
    public static IReadOnlyList<LargeFile> Scan(IEnumerable<string> folders, DateTime? nowUtc = null,
        long minBytes = MinBytes, int minAgeDays = MinAgeDays, CancellationToken ct = default)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = new List<LargeFile>();

        foreach (var folder in folders.Where(Directory.Exists))
        {
            foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", Cleaning.FileSize.Recursive))
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    if (f.Length < minBytes || (f.Attributes & CloudOnly) != 0)
                    {
                        continue;
                    }

                    var newest = f.LastWriteTimeUtc > f.LastAccessTimeUtc ? f.LastWriteTimeUtc : f.LastAccessTimeUtc;

                    if ((now - newest).TotalDays < minAgeDays)
                    {
                        continue;
                    }

                    if (seen.Add(f.FullName))
                    {
                        found.Add(new LargeFile(f.FullName, f.Name, f.Length, newest));
                    }
                }
                catch
                {
                }
            }
        }

        return found.OrderByDescending(f => f.Bytes).Take(MaxResults).ToList();
    }
}
