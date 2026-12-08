using Microsoft.Win32;

namespace WinDoctor.Core.Privacy;

/// <summary>
/// Describes an app that has used a privacy-sensitive capability.
/// </summary>
/// <param name="Capability">The capability, such as camera or microphone.</param>
/// <param name="App">The app name.</param>
/// <param name="LastUsedUtc">When the app last used it, in UTC, if known.</param>
/// <param name="InUseNow">Whether the app is using it now.</param>
public sealed record AppPermission(string Capability, string App, DateTime? LastUsedUtc, bool InUseNow);

/// <summary>
/// Reads which apps may use camera, microphone and location (Windows' ConsentStore). Read-only.
/// </summary>
public static class PermissionScanner
{
    private const string Root = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    /// <summary>
    /// Maps capability keys to display names.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Capabilities = new Dictionary<string, string>
    {
        ["webcam"] = "Camera",
        ["microphone"] = "Microphone",
        ["location"] = "Location",
    };

    /// <summary>
    /// Scans the registry for apps that have used privacy-sensitive capabilities.
    /// </summary>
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

    /// <summary>
    /// Returns a readable app name for a registry key.
    /// </summary>
    public static string DisplayName(string key, bool packaged)
    {
        if (!packaged)
        {
            return Path.GetFileName(key.Replace('#', '\\'));
        }

        var us = key.IndexOf('_');
        return us > 0 ? key[..us] : key;
    }

    /// <summary>
    /// Converts a registry file time value to a UTC date, or null if it is not valid.
    /// </summary>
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
