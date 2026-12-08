using WinDoctor.Core.Cleaning;

namespace WinDoctor.Core.Downloads;

public enum DownloadKind { Installer, Archive, Other }

public sealed record DownloadItem(string Path, string Name, long Bytes, DateTime NewestUtc, DownloadKind Kind)
{
    public int AgeDays(DateTime nowUtc) => (int)(nowUtc - NewestUtc).TotalDays;
}

/// <summary>
/// Finds forgotten items in Downloads: older than 90 days by the newest of created / modified / accessed.
/// </summary>
public static class DownloadsAudit
{
    public const int StaleDays = 90;

    private static readonly HashSet<string> Installers = new(StringComparer.OrdinalIgnoreCase)
        { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".iso" };
    private static readonly HashSet<string> Archives = new(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz" };
    private static readonly HashSet<string> Partial = new(StringComparer.OrdinalIgnoreCase)
        { ".crdownload", ".part", ".partial", ".tmp", ".download" };

    public static DownloadKind Classify(string name)
    {
        var ext = Path.GetExtension(name);

        return Installers.Contains(ext) ? DownloadKind.Installer : Archives.Contains(ext) ? DownloadKind.Archive : DownloadKind.Other;
    }

    public static bool IsPartial(string name) => Partial.Contains(Path.GetExtension(name));

    public static bool IsStale(DateTime newestUtc, DateTime nowUtc) => (nowUtc - newestUtc).TotalDays >= StaleDays;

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
