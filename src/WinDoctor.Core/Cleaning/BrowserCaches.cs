using System.Text.Json;

namespace WinDoctor.Core.Cleaning;

/// <summary>
/// An installed browser profile with its cache folders and extensions.
/// </summary>
public sealed record BrowserProfile(string Browser, string Profile, IReadOnlyList<string> CacheRoots, IReadOnlyList<string> Extensions);

/// <summary>
/// Finds Edge, Chrome, Brave and Firefox profiles. Only cache folders become clean targets; cookies, history and passwords are never touched.
/// </summary>
public static class BrowserCaches
{
    private static readonly (string Browser, string RelativeUserData, string Process)[] Chromium =
    [
        ("Microsoft Edge", @"Microsoft\Edge\User Data", "msedge"),
        ("Google Chrome", @"Google\Chrome\User Data", "chrome"),
        ("Brave", @"BraveSoftware\Brave-Browser\User Data", "brave"),
    ];

    /// <summary>
    /// Finds the browser profiles under the given app data folders.
    /// </summary>
    public static IReadOnlyList<BrowserProfile> FindProfiles(string localAppData, string roamingAppData)
    {
        var list = new List<BrowserProfile>();
        foreach (var (browser, rel, _) in Chromium)
        {
            var userData = Path.Combine(localAppData, rel);
            if (!Directory.Exists(userData))
            {
                continue;
            }

            foreach (var dir in SafeDirs(userData).Where(d => IsChromiumProfile(Path.GetFileName(d))))
            {
                var caches = new[] { "Cache", "Code Cache", "GPUCache" }
                    .Select(c => Path.Combine(dir, c))
                    .Concat([Path.Combine(dir, @"Cache\Cache_Data")])
                    .Where(Directory.Exists).Distinct().ToList();
                // Cache\Cache_Data is inside Cache: keep only the outer folder so nothing is counted twice.
                caches = caches.Where(c => !caches.Any(o => o != c && c.StartsWith(o + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))).ToList();
                list.Add(new BrowserProfile(browser, ProfileName(dir), caches, ChromiumExtensions(dir)));
            }
        }

        var ffRoaming = Path.Combine(roamingAppData, @"Mozilla\Firefox\Profiles");
        var ffLocal = Path.Combine(localAppData, @"Mozilla\Firefox\Profiles");
        foreach (var dir in SafeDirs(ffLocal))
        {
            var caches = new[] { Path.Combine(dir, "cache2"), Path.Combine(dir, "startupCache"), Path.Combine(dir, "thumbnails") }.Where(Directory.Exists).ToList();
            var roamingProfile = Path.Combine(ffRoaming, Path.GetFileName(dir));
            list.Add(new BrowserProfile("Firefox", Path.GetFileName(dir), caches, FirefoxExtensions(roamingProfile)));
        }
        return list;
    }

    /// <summary>
    /// Returns the process name of a browser.
    /// </summary>
    public static string ProcessNameFor(string browser) =>
        Chromium.FirstOrDefault(c => c.Browser == browser).Process ?? "firefox";

    /// <summary>
    /// One clean target per browser, covering every profile's cache folders. Cache only.
    /// </summary>
    public static IReadOnlyList<CleanTarget> Targets(IReadOnlyList<BrowserProfile> profiles) =>
        profiles.GroupBy(p => p.Browser)
            .Select(g => new CleanTarget(
                "browser-" + g.Key.ToLowerInvariant().Replace(' ', '-'),
                $"{g.Key} cache",
                $"Cached web content for {g.Count()} profile(s). Cookies, history, passwords and extensions are not touched. {g.Key} must be closed.",
                g.SelectMany(p => p.CacheRoots).ToList(), false, [ProcessNameFor(g.Key)]))
            .Where(t => t.Roots.Count > 0)
            .ToList();

    private static bool IsChromiumProfile(string name) =>
        name == "Default" || (name.StartsWith("Profile ", StringComparison.Ordinal) && name.Length > 8);

    private static string ProfileName(string dir) => Path.GetFileName(dir);

    private static IEnumerable<string> SafeDirs(string path)
    {
        try
        {
            return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Extension names from each installed manifest. Localised "__MSG_" names fall back to the extension id.
    /// </summary>
    private static List<string> ChromiumExtensions(string profileDir)
    {
        var names = new List<string>();
        foreach (var ext in SafeDirs(Path.Combine(profileDir, "Extensions")))
        {
            try
            {
                var version = SafeDirs(ext).OrderByDescending(v => v, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                var name = Path.GetFileName(ext);
                if (version is not null && File.Exists(Path.Combine(version, "manifest.json")))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(version, "manifest.json")));
                    if (doc.RootElement.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } s && !s.StartsWith("__MSG_", StringComparison.Ordinal))
                    {
                        name = s;
                    }
                }
                names.Add(name);
            }
            catch
            {
            }
        }
        return names;
    }

    private static List<string> FirefoxExtensions(string roamingProfile)
    {
        try
        {
            var file = Path.Combine(roamingProfile, "extensions.json");
            if (!File.Exists(file))
            {
                return [];
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("addons", out var addons))
            {
                return [];
            }

            return addons.EnumerateArray()
                .Where(a => a.TryGetProperty("type", out var t) && t.GetString() == "extension"
                         && a.TryGetProperty("location", out var l) && l.GetString() == "app-profile")
                .Select(a => a.TryGetProperty("defaultLocale", out var dl) && dl.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "")
                .Where(n => n.Length > 0).ToList();
        }
        catch
        {
            return [];
        }
    }
}
