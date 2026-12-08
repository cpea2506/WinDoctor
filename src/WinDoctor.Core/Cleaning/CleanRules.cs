using System.Diagnostics;

namespace WinDoctor.Core.Cleaning;

/// <summary>
/// A cache location that Windows or an app rebuilds on demand. Only its direct children are ever removed.
/// </summary>
public sealed record CleanTarget(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<string> Roots,
    bool RequiresAdmin = false,
    IReadOnlyList<string>? BlockingProcesses = null);

/// <summary>
/// An item inside a clean target.
/// </summary>
/// <param name="Path">The full path of the item.</param>
/// <param name="Bytes">The size of the item.</param>
/// <param name="IsDirectory">Whether the item is a folder.</param>
public sealed record ChildEntry(string Path, long Bytes, bool IsDirectory);

/// <summary>
/// A clean target with the items found in it.
/// </summary>
/// <param name="Target">The target that was scanned.</param>
/// <param name="Children">The items found in the target.</param>
/// <param name="SkipReason">Why the target is skipped, or null when it can be cleaned.</param>
public sealed record CleanCandidate(CleanTarget Target, IReadOnlyList<ChildEntry> Children, string? SkipReason)
{
    /// <summary>
    /// The total size of the items.
    /// </summary>
    public long Bytes => Children.Sum(c => c.Bytes);
}

/// <summary>
/// The built-in rules for what can be cleaned.
/// </summary>
public static class CleanRules
{
    /// <summary>
    /// Returns the default clean targets.
    /// </summary>
    public static IReadOnlyList<CleanTarget> Defaults()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var temp = Path.GetTempPath();

        return
        [
            new("user-temp", "Temporary files", "Scratch files apps left in your temp folder.", [temp]),
            new("crash-dumps", "Crash dumps", "Memory dumps from apps that crashed.", [Path.Combine(local, "CrashDumps")]),
            new("wer", "Error reports", "Windows Error Reporting archives and queues.",
                [Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue")]),
            new("edge-cache", "Microsoft Edge cache", "Cached web content. Edge must be closed.",
                [Path.Combine(local, @"Microsoft\Edge\User Data\Default\Cache\Cache_Data")], false, ["msedge"]),
            new("chrome-cache", "Google Chrome cache", "Cached web content. Chrome must be closed.",
                [Path.Combine(local, @"Google\Chrome\User Data\Default\Cache\Cache_Data")], false, ["chrome"]),
            new("win-temp", "Windows temporary files", "System scratch files.",
                [Path.Combine(win, "Temp")], true),
            new("wu-cache", "Windows Update downloads", "Already-installed update packages.",
                [Path.Combine(win, @"SoftwareDistribution\Download")], true, ["TiWorker", "wuauclt"]),
        ];
    }

    /// <summary>
    /// Package and build caches. Tools download them again when needed, so deleting is safe but the next build is slower.
    /// </summary>
    public static IReadOnlyList<CleanTarget> DeveloperTargets()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        return
        [
            new("nuget-packages", "NuGet packages", "Downloaded .NET packages. Restored on next build.",
                [Path.Combine(profile, @".nuget\packages")], false, ["dotnet", "devenv", "MSBuild"]),
            new("nuget-http", "NuGet web cache", "Cached package lists and downloads.",
                [Path.Combine(local, @"NuGet\v3-cache")]),
            new("npm", "npm cache", "Cached JavaScript packages.", [Path.Combine(local, "npm-cache")], false, ["node", "npm"]),
            new("yarn", "Yarn cache", "Cached JavaScript packages.", [Path.Combine(local, @"Yarn\Cache")], false, ["node", "yarn"]),
            new("pip", "pip cache", "Cached Python packages.", [Path.Combine(local, @"pip\Cache")], false, ["python", "pip"]),
            new("gradle", "Gradle caches", "Cached Java and Android build files.",
                [Path.Combine(profile, @".gradle\caches")], false, ["java", "gradle"]),
            new("cargo", "Cargo registry cache", "Cached Rust crates.",
                [Path.Combine(profile, @".cargo\registry\cache"), Path.Combine(profile, @".cargo\registry\src")], false, ["cargo", "rustc"]),
            new("vscode-cache", "VS Code caches", "Cached code and web content. VS Code must be closed.",
                [Path.Combine(roaming, @"Code\Cache"), Path.Combine(roaming, @"Code\CachedData"), Path.Combine(roaming, @"Code\GPUCache")],
                false, ["Code"]),
        ];
    }

    /// <summary>
    /// Lists what a cleanup would remove. Reads only; deletes nothing.
    /// </summary>
    public static CleanCandidate Scan(CleanTarget target, Func<string, bool>? isRunning = null)
    {
        isRunning ??= name => Process.GetProcessesByName(name).Length > 0;

        var blocker = target.BlockingProcesses?.FirstOrDefault(isRunning);
        if (blocker is not null)
        {
            return new CleanCandidate(target, [], $"{blocker} is running. Close it to include this.");
        }

        var children = new List<ChildEntry>();
        foreach (var root in target.Roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            try
            {
                foreach (var e in new DirectoryInfo(root).EnumerateFileSystemInfos())
                {
                    if (e.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    {
                        continue;
                    }

                    var dir = e is DirectoryInfo;
                    children.Add(new ChildEntry(e.FullName, FileSize.Of(e.FullName), dir));
                }
            }
            catch
            {
                /* unreadable root: show nothing for it */
            }
        }
        return new CleanCandidate(target, children, null);
    }
}
