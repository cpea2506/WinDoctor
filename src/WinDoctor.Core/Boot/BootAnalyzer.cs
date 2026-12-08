using System.Xml.Linq;

namespace WinDoctor.Core.Boot;

/// <summary>
/// One Windows boot as measured by the Diagnostics-Performance log (event 100). Times are in milliseconds.
/// </summary>
public sealed record BootTiming(DateTime TimeUtc, long BootMs, long MainPathMs, long PostBootMs, bool IsDegradation);

/// <summary>
/// A startup app that Windows measured as slowing the boot (event 101).
/// </summary>
public sealed record BootAppImpact(DateTime TimeUtc, string Name, string Path, long TotalMs, long DegradationMs);

/// <summary>
/// Holds the results of a startup analysis.
/// </summary>
/// <param name="Boots">Timings for recent boots.</param>
/// <param name="Apps">Startup impact of apps.</param>
public sealed record BootReport(IReadOnlyList<BootTiming> Boots, IReadOnlyList<BootAppImpact> Apps);

/// <summary>
/// Parses Diagnostics-Performance events. Pure, so it is unit tested with captured XML.
/// </summary>
public static class BootAnalyzer
{
    /// <summary>
    /// The name of the Windows event log that holds boot diagnostics.
    /// </summary>
    public const string LogName = "Microsoft-Windows-Diagnostics-Performance/Operational";

    /// <summary>
    /// Parses one or more &lt;Event&gt; elements (as written by wevtutil or EventRecord.ToXml). Unknown events are skipped.
    /// </summary>
    public static BootReport Parse(string xmlFragments)
    {
        ArgumentNullException.ThrowIfNull(xmlFragments);

        var boots = new List<BootTiming>();
        var apps = new List<BootAppImpact>();
        XElement root;
        try
        {
            root = XElement.Parse("<Events>" + StripDeclarations(xmlFragments) + "</Events>");
        }
        catch
        {
            return new BootReport([], []);
        }

        foreach (var ev in root.Descendants().Where(e => e.Name.LocalName == "Event"))
        {
            var sys = ev.Elements().FirstOrDefault(e => e.Name.LocalName == "System");
            if (sys is null)
            {
                continue;
            }

            var id = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "EventID")?.Value;
            var time = sys.Elements().FirstOrDefault(e => e.Name.LocalName == "TimeCreated")?.Attribute("SystemTime")?.Value;
            if (!DateTime.TryParse(time, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var utc))
            {
                continue;
            }

            var data = ev.Descendants().Where(e => e.Name.LocalName == "Data" && e.Attribute("Name") != null)
                .GroupBy(e => e.Attribute("Name")!.Value)
                .ToDictionary(g => g.Key, g => g.First().Value);

            if (id == "100")
            {
                if (!data.TryGetValue("BootTime", out var bt) || !long.TryParse(bt, out var bootMs))
                {
                    continue;
                }

                boots.Add(new BootTiming(utc, bootMs, Num(data, "MainPathBootTime"), Num(data, "BootPostBootTime"),
                    data.TryGetValue("BootIsDegradation", out var d) && d.Equals("true", StringComparison.OrdinalIgnoreCase)));
            }
            else if (id == "101")
            {
                var name = data.GetValueOrDefault("FriendlyName") is { Length: > 0 } f ? f : data.GetValueOrDefault("Name") ?? "";
                if (name.Length == 0)
                {
                    continue;
                }

                apps.Add(new BootAppImpact(utc, name, data.GetValueOrDefault("Path") ?? "", Num(data, "TotalTime"), Num(data, "DegradationTime")));
            }
        }
        return new BootReport(boots.OrderByDescending(b => b.TimeUtc).ToList(), apps);
    }

    /// <summary>
    /// The slowest apps by how much boot time Windows attributes to them, merged across boots (worst measurement per app).
    /// </summary>
    public static IReadOnlyList<BootAppImpact> TopApps(BootReport report, int take = 10)
    {
        ArgumentNullException.ThrowIfNull(report);

        return report.Apps.GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(a => a.DegradationMs).First())
            .Where(a => a.DegradationMs > 0)
            .OrderByDescending(a => a.DegradationMs)
            .Take(take)
            .ToList();
    }

    /// <summary>
    /// True when the slow app corresponds to a startup item the user can switch off (a per-user, currently enabled one).
    /// </summary>
    public static bool IsSwitchableInStartup(BootAppImpact app, IEnumerable<WinDoctor.Core.Startup.StartupItem> startup)
    {
        ArgumentNullException.ThrowIfNull(startup);

        return startup.Any(s => s.CanToggle && s.Enabled
            && ((app.Path.Length > 0 && s.Command.Contains(System.IO.Path.GetFileName(app.Path), StringComparison.OrdinalIgnoreCase))
                || s.Name.Equals(app.Name, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Formats a duration in milliseconds as seconds when it is a second or longer.
    /// </summary>
    public static string Seconds(long ms) => ms < 1000 ? $"{ms} ms" : $"{ms / 1000.0:0.#} s";

    private static long Num(Dictionary<string, string> d, string key) => d.TryGetValue(key, out var v) && long.TryParse(v, out var n) ? n : 0;

    private static string StripDeclarations(string xml) =>
        System.Text.RegularExpressions.Regex.Replace(xml, @"<\?xml[^>]*\?>", "");
}
