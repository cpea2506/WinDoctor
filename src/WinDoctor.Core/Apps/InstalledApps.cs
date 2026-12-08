using Microsoft.Win32;

namespace WinDoctor.Core.Apps;

public sealed record InstalledApp(string Name, string Publisher, string Version, long SizeBytes, string UninstallCommand);

/// <summary>Desktop apps from the Windows uninstall list, with size, so the biggest and forgotten ones are easy to spot.</summary>
public static class InstalledApps
{
    /// <summary>Apps whose name or publisher contains the search text (any case). An empty search keeps everything.</summary>
    public static IReadOnlyList<InstalledApp> Filter(IEnumerable<InstalledApp> apps, string query)
    {
        string q = query.Trim();
        return apps.Where(a => q.Length == 0
            || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
    }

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
                if (k == null) continue;
                foreach (var sub in k.GetSubKeyNames())
                {
                    using var a = k.OpenSubKey(sub);
                    if (a == null) continue;
                    var app = Read(a);
                    if (app != null) list.Add(app);
                }
            }
            catch { }
        }
        return list.DistinctBy(a => (a.Name, a.Version)).OrderByDescending(a => a.SizeBytes).ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static InstalledApp? Read(RegistryKey a)
    {
        string? name = a.GetValue("DisplayName") as string;
        string? uninstall = a.GetValue("UninstallString") as string;
        bool system = a.GetValue("SystemComponent") is int s && s == 1;
        bool hasParent = a.GetValue("ParentKeyName") != null; // updates and patches
        int kb = a.GetValue("EstimatedSize") is int e ? e : 0;
        if (!ShouldInclude(name, uninstall, system, hasParent)) return null;
        return new InstalledApp(name!.Trim(), (a.GetValue("Publisher") as string ?? "").Trim(),
            a.GetValue("DisplayVersion") as string ?? "", kb * 1024L, uninstall!.Trim());
    }

    public static bool ShouldInclude(string? name, string? uninstall, bool systemComponent, bool isUpdate) =>
        !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(uninstall) && !systemComponent && !isUpdate;

    /// <summary>Splits an uninstall command into program and arguments so it can be started directly, without a shell.</summary>
    public static (string File, string Args) SplitCommand(string command)
    {
        string c = command.Trim();
        if (c.StartsWith('"'))
        {
            int end = c.IndexOf('"', 1);
            if (end > 1) return (c[1..end], c[(end + 1)..].Trim());
        }
        int exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe > 0) return (c[..(exe + 4)], c[(exe + 4)..].Trim());
        int space = c.IndexOf(' ');
        return space > 0 ? (c[..space], c[(space + 1)..].Trim()) : (c, "");
    }
}
