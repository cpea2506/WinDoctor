using System.Diagnostics;
using Microsoft.Win32;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.Core.Leftovers;

public sealed record LeftoverFolder(string Path, string Name, long Bytes, DateTime LastWriteUtc);

/// <summary>
/// Finds app data folders whose app is no longer installed. A hint, not proof: results are reviewed by the user
/// and go to the Recycle Bin.
/// </summary>
public static class LeftoverFinder
{
    public const int MinAgeDays = 90;

    private static readonly HashSet<string> ProtectedNames = new(StringComparer.Ordinal)
    {
        "packages", "temp", "programs", "packagecache", "comms", "connecteddevices", "d3dscache", "publishers",
        "virtualstore", "uso", "usoshared", "usoprivate", "softwaredistribution", "applicationdata", "desktop",
        "documents", "startmenu", "templates", "ssh", "regid", "history", "inetcache", "crashdumps", "diagtrack",
        // Windows components and shared runtimes that never appear in the uninstall list
        "connecteddevicesplatform", "isolatedstorage", "speech", "onedrive", "toastnotificationmanagercompat",
        "voiceaccess", "identitynexusintegration", "servicehub", "spotlight", "peerdistrepub", "tiledatalayer",
        "placeholdertilelogofolder", "iconcache", "backup", "cache", "caches", "logs", "crashreportclient", "cef",
        "sentry", "boostinterprocess", "squirreltemp", "squirrelmachineinstalls",
        // Package caches belong on the Developer data page
        "npmcache", "npm", "yarn", "pnpm", "pnpmstate", "pip", "nuget", "gradle", "cargo", "node", "python", "go",
    };

    public static IReadOnlyList<string> Roots() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    ];

    public static string Normalize(string s) =>
        new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static bool IsProtected(string folderName)
    {
        var n = Normalize(folderName);
        return n.Length < 3 || ProtectedNames.Contains(n) || n.StartsWith("microsoft") || n.StartsWith("windows")
            || n.StartsWith("regid") || folderName.StartsWith('.');
    }

    /// <summary>
    /// True when some installed app, publisher, install folder or running process resembles the folder name.
    /// </summary>
    public static bool LooksInstalled(string folderName, IReadOnlyCollection<string> installedNormalized)
    {
        var f = Normalize(folderName);
        foreach (var s in installedNormalized)
        {
            if (s.Length < 3)
            {
                continue;
            }

            if (s.Contains(f, StringComparison.Ordinal))
            {
                return true;
            }

            if (s.Length >= 4 && f.Contains(s, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    public static IReadOnlySet<string> InstalledNames()
    {
        var set = new HashSet<string>();
        void Add(string? v) { if (!string.IsNullOrWhiteSpace(v)) { set.Add(Normalize(v)); } }

        foreach (var (hive, path) in new[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        })
        {
            try
            {
                using var k = hive.OpenSubKey(path);
                if (k is null)
                {
                    continue;
                }

                foreach (var sub in k.GetSubKeyNames())
                {
                    using var a = k.OpenSubKey(sub);
                    Add(a?.GetValue("DisplayName") as string);
                    Add(a?.GetValue("Publisher") as string);
                    if (a?.GetValue("InstallLocation") is string { Length: > 0 } loc)
                    {
                        Add(System.IO.Path.GetFileName(loc.TrimEnd('\\')));
                    }
                }
            }
            catch
            {
            }
        }

        foreach (var pf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            try
            {
                foreach (var d in Directory.EnumerateDirectories(Environment.GetFolderPath(pf)))
                {
                    Add(System.IO.Path.GetFileName(d));
                }
            }
            catch
            {
            }
        }

        try
        {
            foreach (var p in Process.GetProcesses())
            {
                Add(p.ProcessName);
                p.Dispose();
            }
        }
        catch
        {
        }

        // Command-line tools on PATH (lazygit, bat, ...) are installed even when no process is running.
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(Environment.ExpandEnvironmentVariables(dir.Trim()), "*.exe"))
                {
                    Add(System.IO.Path.GetFileNameWithoutExtension(f));
                }
            }
            catch
            {
            }
        }
        try
        {
            foreach (var d in Directory.EnumerateDirectories(
                System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")))
            {
                Add(System.IO.Path.GetFileName(d));
            }
        }
        catch
        {
        }
        return set;
    }

    public static IReadOnlyList<LeftoverFolder> Scan(DateTime? nowUtc = null, IEnumerable<string>? roots = null,
        IReadOnlyCollection<string>? installed = null, CancellationToken ct = default)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        installed ??= InstalledNames();
        var result = new List<LeftoverFolder>();

        foreach (var root in roots ?? Roots())
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var d in new DirectoryInfo(root).EnumerateDirectories())
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (d.Attributes.HasFlag(FileAttributes.ReparsePoint) || d.Attributes.HasFlag(FileAttributes.System))
                    {
                        continue;
                    }

                    if (IsProtected(d.Name) || LooksInstalled(d.Name, installed))
                    {
                        continue;
                    }
                    // A folder's own timestamp only changes when direct children do, so look at the files inside.
                    var newest = FileSize.NewestWrite(d.FullName);
                    if ((now - newest).TotalDays < MinAgeDays)
                    {
                        continue;
                    }

                    var size = FileSize.Of(d.FullName);
                    if (size == 0)
                    {
                        continue;
                    }

                    result.Add(new LeftoverFolder(d.FullName, d.Name, size, newest));
                }
                catch
                {
                }
            }
        }
        return result.OrderByDescending(r => r.Bytes).ToList();
    }
}
