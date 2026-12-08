using Microsoft.Win32;

namespace WinDoctor.Core.Privacy;

public sealed record AppPermission(string Capability, string App, DateTime? LastUsedUtc, bool InUseNow);

/// <summary>
/// Reads which apps may use camera, microphone and location (Windows' ConsentStore). Read-only.
/// </summary>
public static class PermissionScanner
{
    private const string Root = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public static readonly IReadOnlyDictionary<string, string> Capabilities = new Dictionary<string, string>
    {
        ["webcam"] = "Camera",
        ["microphone"] = "Microphone",
        ["location"] = "Location",
    };

    public static IReadOnlyList<AppPermission> Scan()
    {
        var list = new List<AppPermission>();
        foreach (var (key, label) in Capabilities)
        {
            try
            {
                using var cap = Registry.CurrentUser.OpenSubKey(Root + key);
                if (cap is null)
                {
                    continue;
                }

                foreach (var sub in cap.GetSubKeyNames())
                {
                    using var k = cap.OpenSubKey(sub);
                    if (k is null)
                    {
                        continue;
                    }

                    if (sub == "NonPackaged")
                    {
                        foreach (var app in k.GetSubKeyNames())
                        {
                            using var a = k.OpenSubKey(app);
                            Add(list, label, DisplayName(app, packaged: false), a);
                        }
                    }
                    else
                    {
                        Add(list, label, DisplayName(sub, packaged: true), k);
                    }
                }
            }
            catch
            {
            }
        }
        return list.OrderBy(p => p.Capability).ThenByDescending(p => p.LastUsedUtc ?? DateTime.MinValue).ToList();
    }

    public static string DisplayName(string key, bool packaged)
    {
        if (!packaged)
        {
            return Path.GetFileName(key.Replace('#', '\\'));
        }

        var us = key.IndexOf('_');
        return us > 0 ? key[..us] : key;
    }

    public static DateTime? FromFileTime(object? v) =>
        v is long t && t > 0 ? DateTime.FromFileTimeUtc(t) : null;

    private static void Add(List<AppPermission> list, string label, string name, RegistryKey? k)
    {
        if (k?.GetValue("Value") as string != "Allow")
        {
            return;
        }

        var start = FromFileTime(k.GetValue("LastUsedTimeStart"));
        var stop = FromFileTime(k.GetValue("LastUsedTimeStop"));
        var inUse = start is not null && (stop is null || start > stop);
        list.Add(new AppPermission(label, name, start, inUse));
    }
}
