using WinDoctor.Core.Cleaning;

namespace WinDoctor.Core.Downloads;

/// <summary>
/// The broad kind of a downloaded item.
/// </summary>
public enum DownloadKind
{
    /// <summary>
    /// An installer or disk image.
    /// </summary>
    Installer,

    /// <summary>
    /// A compressed archive.
    /// </summary>
    Archive,

    /// <summary>
    /// Anything else, including folders.
    /// </summary>
    Other,
}

/// <summary>
/// One forgotten item in the Downloads folder.
/// </summary>
/// <param name="Path">The full path of the item.</param>
/// <param name="Name">The file or folder name.</param>
/// <param name="Bytes">The size on disk in bytes.</param>
/// <param name="NewestUtc">The newest of the created, modified and accessed times.</param>
/// <param name="Kind">The broad kind of the item.</param>
public sealed record DownloadItem(string Path, string Name, long Bytes, DateTime NewestUtc, DownloadKind Kind)
{
    /// <summary>
    /// How many whole days old the item is at the given time.
    /// </summary>
    public int AgeDays(DateTime nowUtc) => (int)(nowUtc - NewestUtc).TotalDays;
}

/// <summary>
/// Finds forgotten items in Downloads: older than 90 days by the newest of created / modified / accessed.
/// </summary>
public static class DownloadsAudit
{
    /// <summary>
    /// Days of inactivity after which an item counts as forgotten.
    /// </summary>
    public const int StaleDays = 90;

    private static readonly HashSet<string> Installers = new(StringComparer.OrdinalIgnoreCase)
        { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".iso" };
    private static readonly HashSet<string> Archives = new(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz" };
    private static readonly HashSet<string> Partial = new(StringComparer.OrdinalIgnoreCase)
        { ".crdownload", ".part", ".partial", ".tmp", ".download" };

    /// <summary>
    /// Classifies a file name by its extension.
    /// </summary>
    public static DownloadKind Classify(string name)
    {
        var ext = Path.GetExtension(name);

        return Installers.Contains(ext) ? DownloadKind.Installer : Archives.Contains(ext) ? DownloadKind.Archive : DownloadKind.Other;
    }

    /// <summary>
    /// Whether the name looks like an unfinished download.
    /// </summary>
    public static bool IsPartial(string name) => Partial.Contains(Path.GetExtension(name));

    /// <summary>
    /// Whether an item last touched at the given time counts as forgotten.
    /// </summary>
    public static bool IsStale(DateTime newestUtc, DateTime nowUtc) => (nowUtc - newestUtc).TotalDays >= StaleDays;

    /// <summary>
    /// Lists the forgotten items in a folder, largest first.
    /// </summary>
    public static IReadOnlyList<DownloadItem> Scan(string folder, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var list = new List<DownloadItem>();

        if (!Directory.Exists(folder))
        {
            return list;
        }

        foreach (var e in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            try
            {
                if (e.Attributes.HasFlag(FileAttributes.ReparsePoint) || IsPartial(e.Name))
                {
                    continue;
                }

                var newest = new[] { e.CreationTimeUtc, e.LastWriteTimeUtc, e.LastAccessTimeUtc }.Max();

                if (!IsStale(newest, now))
                {
                    continue;
                }

                var kind = e is DirectoryInfo ? DownloadKind.Other : Classify(e.Name);
                list.Add(new DownloadItem(e.FullName, e.Name, FileSize.Of(e.FullName), newest, kind));
            }
            catch
            {
            }
        }

        return list.OrderByDescending(i => i.Bytes).ToList();
    }
}
