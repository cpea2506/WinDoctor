using System.Buffers;
using System.Security.Cryptography;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.Core.Duplicates;

/// <summary>
/// One file inside a set of duplicates.
/// </summary>
/// <param name="Path">The full file path.</param>
/// <param name="Bytes">The file size in bytes.</param>
/// <param name="ModifiedUtc">When the file was last modified, in UTC.</param>
public sealed record DuplicateFile(string Path, long Bytes, DateTime ModifiedUtc);

/// <summary>
/// Files with identical content. <see cref="Files"/> is ordered oldest first; the first one is the keeper.
/// </summary>
public sealed record DuplicateSet(string Hash, long Bytes, IReadOnlyList<DuplicateFile> Files)
{
    /// <summary>
    /// The oldest file, which is the one to keep.
    /// </summary>
    public DuplicateFile Keeper => Files[0];

    /// <summary>
    /// The other files, which could be removed.
    /// </summary>
    public IEnumerable<DuplicateFile> Extras => Files.Skip(1);

    /// <summary>
    /// The space freed by removing every extra copy.
    /// </summary>
    public long ReclaimableBytes => Bytes * (Files.Count - 1);
}

/// <summary>
/// The result of a duplicate scan.
/// </summary>
/// <param name="Sets">The groups of identical files found.</param>
/// <param name="FilesExamined">How many files were compared.</param>
public sealed record DuplicateScan(IReadOnlyList<DuplicateSet> Sets, int FilesExamined);

/// <summary>
/// Finds identical files by size, then a quick partial hash, then a full SHA-256. Reads only; deleting is separate and guarded.
/// </summary>
public static class DuplicateFinder
{
    /// <summary>
    /// Files smaller than this are ignored by default.
    /// </summary>
    public const long DefaultMinBytes = 256 * 1024;
    private const int PartialBytes = 64 * 1024;

    /// <summary>
    /// Finds sets of identical files under the given folders.
    /// </summary>
    public static DuplicateScan Find(IEnumerable<string> roots, long minBytes = DefaultMinBytes,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var bySize = new Dictionary<long, List<FileInfo>>();
        var examined = 0;

        foreach (var root in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var f in Walk(new DirectoryInfo(root), ct))
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    if (f.Length < minBytes || f.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    {
                        continue;
                    }

                    if (!bySize.TryGetValue(f.Length, out var l))
                    {
                        bySize[f.Length] = l = [];
                    }
                    // The same file reached through two roots (or a root inside another) must not count as a duplicate of itself.
                    if (!l.Any(x => x.FullName.Equals(f.FullName, StringComparison.OrdinalIgnoreCase)))
                    {
                        l.Add(f);
                    }

                    if (++examined % 500 == 0)
                    {
                        progress?.Report($"Looked at {examined:N0} files");
                    }
                }
                catch
                {
                }
            }
        }

        var sets = new List<DuplicateSet>();
        var candidates = bySize.Where(kv => kv.Value.Count > 1).ToList();
        var done = 0;

        foreach (var (size, files) in candidates)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Comparing files ({++done} of {candidates.Count} size groups)");
            var byPartial = files.GroupBy(f => Hash(f.FullName, PartialBytes)).Where(g => g.Key is not null && g.Count() > 1);

            foreach (var pg in byPartial)
            {
                foreach (var fg in pg.GroupBy(f => Hash(f.FullName, long.MaxValue)).Where(g => g.Key is not null && g.Count() > 1))
                {
                    var ordered = fg.OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.FullName, StringComparer.OrdinalIgnoreCase)
                        .Select(f => new DuplicateFile(f.FullName, size, f.LastWriteTimeUtc)).ToList();
                    sets.Add(new DuplicateSet(fg.Key!, size, ordered));
                }
            }
        }

        return new DuplicateScan(sets.OrderByDescending(s => s.ReclaimableBytes).ToList(), examined);
    }

    /// <summary>
    /// Folders that hold program or package files. Identical files there are intentional, and removing one can break a tool.
    /// </summary>
    public static readonly IReadOnlySet<string> SkippedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".svn", ".hg", ".vs", ".venv", "venv", "site-packages", "__pycache__", "bin", "obj",
        "packages", "WindowsPowerShell", "PowerShell", "WindowsApps", "AppData", ".nuget", ".gradle", ".cargo", ".m2", ".vscode", ".idea",
    };

    private static IEnumerable<FileInfo> Walk(DirectoryInfo root, CancellationToken ct)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = pending.Pop();
            IEnumerable<FileInfo> files;
            IEnumerable<DirectoryInfo> subs;

            try
            {
                files = dir.EnumerateFiles().ToList();
                subs = dir.EnumerateDirectories().Where(d =>
                    !d.Attributes.HasFlag(FileAttributes.ReparsePoint) && !SkippedFolders.Contains(d.Name)).ToList();
            }
            catch
            {
                continue;
            }
            // unreadable folder: skip it
            foreach (var f in files)
            {
                yield return f;
            }

            foreach (var d in subs)
            {
                pending.Push(d);
            }
        }
    }

    /// <summary>
    /// Safety rule: at least one copy of every set always stays. From the paths the user picked, returns only those
    /// that can go (the keeper chosen in each set is re-checked on disk), and explains what was held back.
    /// </summary>
    public static (IReadOnlyList<string> Allowed, IReadOnlyList<string> Notes) EnforceKeeper(
        IEnumerable<DuplicateSet> sets, IEnumerable<string> selectedPaths)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(selectedPaths);

        var selected = new HashSet<string>(selectedPaths, StringComparer.OrdinalIgnoreCase);
        var allowed = new List<string>();
        var notes = new List<string>();

        foreach (var set in sets)
        {
            var picked = set.Files.Where(f => selected.Contains(f.Path)).ToList();

            if (picked.Count == 0)
            {
                continue;
            }
            // Copies that stay: everything not picked and still on disk.
            var someoneStays = set.Files.Any(f => !selected.Contains(f.Path) && File.Exists(f.Path));

            if (!someoneStays)
            {
                var keep = set.Files.FirstOrDefault(f => File.Exists(f.Path));

                if (keep is null)
                {
                    continue;
                }

                picked = picked.Where(f => !f.Path.Equals(keep.Path, StringComparison.OrdinalIgnoreCase)).ToList();
                notes.Add($"{System.IO.Path.GetFileName(keep.Path)}: kept one copy because every copy was selected.");
            }

            allowed.AddRange(picked.Select(f => f.Path));
        }

        return (allowed, notes);
    }

    private static string? Hash(string path, long limit)
    {
        try
        {
            // Partial hashes read a few KB per file and are the hot loop of a scan, so they use no stream buffer and a pooled array.
            var wholeFile = limit == long.MaxValue;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, wholeFile ? 81920 : 0, FileOptions.SequentialScan);

            if (wholeFile)
            {
                return Convert.ToHexString(SHA256.HashData(fs));
            }

            var rented = ArrayPool<byte>.Shared.Rent((int)Math.Min(limit, fs.Length));

            try
            {
                var length = (int)Math.Min(limit, fs.Length);
                var read = fs.ReadAtLeast(rented.AsSpan(0, length), length, throwOnEndOfStream: false);

                return Convert.ToHexString(SHA256.HashData(rented.AsSpan(0, read)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
        catch
        {
            return null;
        }
    }
}