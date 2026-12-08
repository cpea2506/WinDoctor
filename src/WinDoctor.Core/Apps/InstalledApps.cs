using Microsoft.Win32;

namespace WinDoctor.Core.Apps;

/// <summary>
/// An installed program.
/// </summary>
/// <param name="Name">The display name.</param>
/// <param name="Publisher">The publisher.</param>
/// <param name="Version">The installed version.</param>
/// <param name="SizeBytes">The estimated size.</param>
/// <param name="UninstallCommand">The command that uninstalls the program.</param>
public sealed record InstalledApp(string Name, string Publisher, string Version, long SizeBytes, string UninstallCommand);

/// <summary>
/// Desktop apps from the Windows uninstall list, with size, so the biggest and forgotten ones are easy to spot.
/// </summary>
public static class InstalledApps
{
    /// <summary>
    /// Apps whose name or publisher contains the search text (any case). An empty search keeps everything.
    /// </summary>
    public static IReadOnlyList<InstalledApp> Filter(IEnumerable<InstalledApp> apps, string query)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(query);

        var q = query.Trim();
        return apps.Where(a => q.Length == 0
            || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>
    /// Lists the installed programs.
    /// </summary>
    public static IReadOnlyList<InstalledApp> Scan()
    {
        var list = new List<InstalledApp>();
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
                    if (a is null)
                    {
                        continue;
                    }

                    var app = Read(a);
                    if (app is not null)
                    {
                        list.Add(app);
                    }
                }
            }
            catch
            {
            }
        }
        return list.DistinctBy(a => (a.Name, a.Version)).OrderByDescending(a => a.SizeBytes).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static InstalledApp? Read(RegistryKey a)
    {
        var name = a.GetValue("DisplayName") as string;
        var uninstall = a.GetValue("UninstallString") as string;
        var system = a.GetValue("SystemComponent") is int s && s == 1;
        var hasParent = a.GetValue("ParentKeyName") != null; // updates and patches
        var kb = a.GetValue("EstimatedSize") is int e ? e : 0;
        if (!ShouldInclude(name, uninstall, system, hasParent))
        {
            return null;
        }

        return new InstalledApp(name!.Trim(), (a.GetValue("Publisher") as string ?? "").Trim(),
            a.GetValue("DisplayVersion") as string ?? "", kb * 1024L, uninstall!.Trim());
    }

    /// <summary>
    /// Returns whether an entry is a real program that should be listed.
    /// </summary>
    public static bool ShouldInclude(string? name, string? uninstall, bool systemComponent, bool isUpdate) =>
        !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(uninstall) && !systemComponent && !isUpdate;

    /// <summary>
    /// Splits an uninstall command into program and arguments so it can be started directly, without a shell.
    /// </summary>
    public static (string File, string Args) SplitCommand(string command)
    {
        var c = command.Trim();
        if (c.StartsWith('"'))
        {
            var end = c.IndexOf('"', 1);
            if (end > 1)
            {
                return (c[1..end], c[(end + 1)..].Trim());
            }
        }
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe > 0)
        {
            return (c[..(exe + 4)], c[(exe + 4)..].Trim());
        }

        var space = c.IndexOf(' ');
        return space > 0 ? (c[..space], c[(space + 1)..].Trim()) : (c, "");
    }
}
