using Microsoft.Win32;

namespace WinDoctor.Core.Startup;

/// <summary>
/// Whose startup list an item belongs to.
/// </summary>
public enum StartupScope
{
    /// <summary>
    /// The current user only.
    /// </summary>
    User,

    /// <summary>
    /// All users of the PC.
    /// </summary>
    Machine,
}

/// <summary>
/// Where a startup item is registered.
/// </summary>
public enum StartupSource
{
    /// <summary>
    /// A Run key in the registry.
    /// </summary>
    Registry,

    /// <summary>
    /// A shortcut in a Startup folder.
    /// </summary>
    Folder,
}

/// <summary>
/// One program that starts with Windows. Enabled state follows Task Manager's StartupApproved keys.
/// </summary>
public sealed record StartupItem(
    string Name,
    string Command,
    StartupScope Scope,
    StartupSource Source,
    bool Enabled,
    bool ProgramMissing,
    string ValueName,
    string RunKeyPath,
    string ApprovedKeyPath)
{
    /// <summary>
    /// Whether the item can be turned on or off without administrator rights.
    /// </summary>
    public bool CanToggle => Scope == StartupScope.User;

    /// <summary>
    /// Whether the item is a broken per-user Run entry that can be deleted.
    /// </summary>
    public bool CanRemove => Scope == StartupScope.User && Source == StartupSource.Registry && ProgramMissing;
}

/// <summary>
/// Lists and changes the programs that start with Windows.
/// </summary>
public static class StartupScanner
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Wow64RunPath = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    /// <summary>
    /// Lists every startup item, per-user ones first.
    /// </summary>
    public static IReadOnlyList<StartupItem> Scan()
    {
        var list = new List<StartupItem>();
        AddRun(list, Registry.CurrentUser, RunPath, StartupScope.User, Approved + "Run");
        AddRun(list, Registry.LocalMachine, RunPath, StartupScope.Machine, Approved + "Run");
        AddRun(list, Registry.LocalMachine, Wow64RunPath, StartupScope.Machine, Approved + "Run32");
        AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupScope.User, Registry.CurrentUser);
        AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupScope.Machine, Registry.LocalMachine);
        return list.OrderBy(i => i.Scope).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Disable or enable (reversible). Only the current user's items can be changed without admin.
    /// </summary>
    public static bool SetEnabled(StartupItem item, bool enable)
    {
        if (!item.CanToggle)
        {
            return false;
        }

        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(item.ApprovedKeyPath);
            k.SetValue(item.ValueName, ApprovalBytes(enable, DateTime.UtcNow), RegistryValueKind.Binary);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Deletes a broken (program missing) per-user Run entry.
    /// </summary>
    public static bool RemoveBroken(StartupItem item)
    {
        if (!item.CanRemove)
        {
            return false;
        }

        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(item.RunKeyPath, writable: true))
            {
                k?.DeleteValue(item.ValueName, throwOnMissingValue: false);
            }

            using (var a = Registry.CurrentUser.OpenSubKey(item.ApprovedKeyPath, writable: true))
            {
                a?.DeleteValue(item.ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---- pure helpers (unit tested) ----

    /// <summary>
    /// Builds the StartupApproved value that turns an item on or off.
    /// </summary>
    public static byte[] ApprovalBytes(bool enable, DateTime nowUtc)
    {
        var b = new byte[12];
        b[0] = enable ? (byte)2 : (byte)3;
        if (!enable)
        {
            BitConverter.GetBytes(nowUtc.ToFileTimeUtc()).CopyTo(b, 4);
        }

        return b;
    }

    /// <summary>
    /// Odd first byte means disabled (3); 2 or 6 means enabled. Missing means enabled.
    /// </summary>
    public static bool IsEnabled(byte[]? approval) => approval is not { Length: > 0 } || (approval[0] & 1) == 0;

    /// <summary>
    /// Extracts the program path from a startup command line.
    /// </summary>
    public static string? ParseExecutable(string command)
    {
        var c = command.Trim();
        if (c.Length == 0)
        {
            return null;
        }

        if (c[0] == '"')
        {
            var end = c.IndexOf('"', 1);
            return end > 1 ? c[1..end] : null;
        }
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe > 0)
        {
            return c[..(exe + 4)];
        }

        var space = c.IndexOf(' ');
        return space > 0 ? c[..space] : c;
    }

    /// <summary>
    /// Only a rooted path that does not exist counts as missing; bare names like rundll32 are never flagged.
    /// </summary>
    public static bool IsMissing(string? exe)
    {
        if (exe is null)
        {
            return false;
        }

        var e = Environment.ExpandEnvironmentVariables(exe);
        return Path.IsPathRooted(e) && !File.Exists(e);
    }

    // ---- scanning ----

    private static void AddRun(List<StartupItem> list, RegistryKey hive, string path, StartupScope scope, string approvedPath)
    {
        try
        {
            using var run = hive.OpenSubKey(path);
            if (run is null)
            {
                return;
            }

            using var approved = hive.OpenSubKey(approvedPath);
            foreach (var name in run.GetValueNames())
            {
                var cmd = run.GetValue(name)?.ToString() ?? "";
                var enabled = IsEnabled(approved?.GetValue(name) as byte[]);
                list.Add(new StartupItem(name, cmd, scope, StartupSource.Registry, enabled,
                    IsMissing(ParseExecutable(cmd)), name, path, approvedPath));
            }
        }
        catch
        {
        }
    }

    private static void AddFolder(List<StartupItem> list, string folder, StartupScope scope, RegistryKey hive)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return;
            }

            var approvedPath = Approved + "StartupFolder";
            using var approved = hive.OpenSubKey(approvedPath);
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                var name = Path.GetFileName(file);
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                list.Add(new StartupItem(Path.GetFileNameWithoutExtension(name), file, scope, StartupSource.Folder,
                    IsEnabled(approved?.GetValue(name) as byte[]), false, name, folder, approvedPath));
            }
        }
        catch
        {
        }
    }
}
