
namespace WinDoctor.Navigation;

/// <summary>
/// A place in the app: a sidebar page or a tab inside one. The command palette lists every one of these.
/// </summary>
public sealed record Dest(string Key, string Glyph, string NavTag, string Fallback, string Keywords = "");

/// <summary>
/// One place that knows which pages sit behind which sidebar entry, so the sidebar, tabs and Ctrl+K cannot drift apart.
/// </summary>
public static class NavMap
{
    /// <summary>
    /// All navigation destinations.
    /// </summary>
    public static IReadOnlyList<Dest> All { get; } =
    [
        new("overview", "", "overview", "Overview", "home health score"),
        new("checks", "", "checks", "Checks", "scan security updates drivers defender firewall"),
        new("processes", "", "processes", "Processes", "tasks cpu memory"),
        new("crashes", "", "diagnostics", "Crashes", "blue screen bsod errors events"),
        new("hardware", "", "diagnostics", "Disk and battery", "smart health ssd drive battery wear"),
        new("boot", "", "diagnostics", "Boot time", "startup speed slow"),
        new("network", "", "diagnostics", "Network", "wifi dns latency ping"),
        new("clean", "", "clean", "Temp files and caches", "junk temporary"),
        new("browsers", "", "clean", "Browser cache", "edge chrome firefox brave extensions"),
        new("developer", "", "clean", "Developer data", "nuget npm pip gradle cargo"),
        new("downloads", "", "files", "Downloads", "old files"),
        new("largeold", "", "files", "Large and old files", "big space"),
        new("duplicates", "", "files", "Duplicate files", "copies identical"),
        new("leftovers", "", "files", "Leftovers", "uninstalled app data"),
        new("apps", "", "apps", "Installed apps", "uninstall programs"),
        new("updates", "", "apps", "App updates", "winget upgrade"),
        new("startup", "", "startup", "Startup programs", "login boot"),
        new("tasks", "", "startup", "Tasks and services", "scheduled audit disable background"),
        new("permissions", "", "permissions", "Permissions", "camera microphone location privacy"),
        new("maintenance", "", "maintenance", "Repair tasks", "sfc dism reset"),
        new("restore", "", "maintenance", "Restore points", "system restore undo checkpoint"),
        new("settings", "", "settings", "Settings", "theme schedule tray"),
        new("about", "", "about", "About", "version"),
    ];

    /// <summary>
    /// Returns the localized title of a destination.
    /// </summary>
    public static string Title(Dest d) => Strings.Get("Page_" + d.Key, d.Fallback);

    /// <summary>
    /// Finds a destination by its key, or null.
    /// </summary>
    public static Dest? Find(string key) => All.FirstOrDefault(d => d.Key == key);

    /// <summary>
    /// Tabs for a sidebar entry that hosts several pages; null for a plain page.
    /// </summary>
    public static IReadOnlyList<TabSpec>? TabsFor(string navTag)
    {
        TabSpec T(string key, Type page, object? p = null) => new(key, Title(Find(key)!), page, p);

        return navTag switch
        {
            "diagnostics" => [T("crashes", typeof(InsightPage), InsightKind.Crashes), T("hardware", typeof(InsightPage), InsightKind.Hardware),
                T("boot", typeof(InsightPage), InsightKind.Boot), T("network", typeof(InsightPage), InsightKind.Network)],
            "clean" => [T("clean", typeof(ReviewPage), ReviewKind.Clean), T("browsers", typeof(ReviewPage), ReviewKind.Browsers),
                T("developer", typeof(ReviewPage), ReviewKind.Developer)],
            "files" => [T("downloads", typeof(ReviewPage), ReviewKind.Downloads), T("largeold", typeof(ReviewPage), ReviewKind.LargeOld),
                T("duplicates", typeof(ReviewPage), ReviewKind.Duplicates), T("leftovers", typeof(ReviewPage), ReviewKind.Leftovers)],
            "apps" => [T("apps", typeof(AppsPage)), T("updates", typeof(ReviewPage), ReviewKind.Updates)],
            "startup" => [T("startup", typeof(StartupPage)), T("tasks", typeof(ReviewPage), ReviewKind.Audit)],
            "maintenance" => [T("maintenance", typeof(MaintenancePage)), T("restore", typeof(InsightPage), InsightKind.Restore)],
            _ => null,
        };
    }

    /// <summary>
    /// Returns the page type and parameter for a navigation tag.
    /// </summary>
    public static (Type Page, object? Parameter) PlainPage(string tag) => tag switch
    {
        "overview" => (typeof(OverviewPage), null),
        "checks" => (typeof(ChecksPage), null),
        "processes" => (typeof(ProcessesPage), null),
        "permissions" => (typeof(PermissionsPage), null),
        "settings" => (typeof(SettingsPage), null),
        _ => (typeof(AboutPage), null),
    };
}
