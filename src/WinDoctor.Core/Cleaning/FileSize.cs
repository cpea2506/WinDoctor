namespace WinDoctor.Core.Cleaning;

/// <summary>
/// Measures and formats file and folder sizes.
/// </summary>
public static class FileSize
{
    /// <summary>
    /// Enumeration options that include subfolders and skip links and inaccessible entries.
    /// </summary>
    public static readonly EnumerationOptions Recursive = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    /// <summary>
    /// Size of a file or the total of a folder. Links are not followed. Unreadable parts count as 0.
    /// </summary>
    public static long Of(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                return new FileInfo(path).Length;
            }

            if (!Directory.Exists(path))
            {
                return 0;
            }

            long total = 0;

            foreach (var f in new DirectoryInfo(path).EnumerateFiles("*", Recursive))
            {
                try
                {
                    total += f.Length;
                }
                catch
                {
                }
            }

            return total;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// Newest write time of any file inside (capped at 20,000 files), or the folder's own time when empty.
    /// </summary>
    public static DateTime NewestWrite(string folder)
    {
        var newest = DateTime.MinValue;
        var seen = 0;

        try
        {
            foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", Recursive))
            {
                try
                {
                    if (f.LastWriteTimeUtc > newest)
                    {
                        newest = f.LastWriteTimeUtc;
                    }
                }
                catch
                {
                }

                if (++seen >= 20000)
                {
                    break;
                }
            }

            return newest == DateTime.MinValue ? Directory.GetLastWriteTimeUtc(folder) : newest;
        }
        catch
        {
            return DateTime.UtcNow;
        }
        // unreadable: treat as recent so it is never offered
    }

    /// <summary>
    /// Whole-number-friendly gigabytes, for memory totals: "7.5 GB".
    /// </summary>
    public static string Gigabytes(long bytes) => $"{bytes / (double)(1L << 30):0.0} GB";

    /// <summary>
    /// Process memory: GB with one decimal from 1 GB up, otherwise whole MB.
    /// </summary>
    public static string Memory(long bytes) => bytes >= 1L << 30 ? Gigabytes(bytes) : $"{bytes / (double)(1L << 20):0} MB";

    /// <summary>
    /// Formats a byte count as a short size such as "1.5 GB".
    /// </summary>
    public static string Format(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.#} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0} KB",
        _ => $"{bytes} B",
    };
}
