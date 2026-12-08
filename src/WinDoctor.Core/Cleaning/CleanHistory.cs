using System.Text.Json;

namespace WinDoctor.Core.Cleaning;

public sealed record CleanEntry(DateTime AtUtc, long Bytes, int Items, string Source);

public sealed record DayTotal(DateTime Day, long Bytes);

/// <summary>
/// Remembers how much space each cleanup freed, for the Overview chart. Stored in %LocalAppData%\WinDoctor\history.json.
/// </summary>
public static class CleanHistory
{
    public const int MaxEntries = 500;

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDoctor", "history.json");

    public static IReadOnlyList<CleanEntry> Load(string? path = null)
    {
        try
        {
            var p = path ?? DefaultPath;

            if (File.Exists(p))
            {
                return JsonSerializer.Deserialize<List<CleanEntry>>(File.ReadAllText(p)) ?? [];
            }
        }
        catch
        {
        }

        return [];
    }

    /// <summary>
    /// Appends one entry. Entries that freed nothing are not recorded.
    /// </summary>
    public static bool Add(CleanEntry entry, string? path = null)
    {
        if (entry.Bytes <= 0)
        {
            return false;
        }

        try
        {
            var p = path ?? DefaultPath;
            var all = Load(p).Append(entry).TakeLast(MaxEntries).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            var tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(all));
            File.Move(tmp, p, overwrite: true);

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Freed bytes per local day for the last <paramref name="days"/> days, oldest first, zero-filled.
    /// </summary>
    public static IReadOnlyList<DayTotal> PerDay(IEnumerable<CleanEntry> entries, DateTime nowLocal, int days)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var start = nowLocal.Date.AddDays(-(days - 1));
        var byDay = entries
            .Select(e => (Day: e.AtUtc.ToLocalTime().Date, e.Bytes))
            .Where(x => x.Day >= start && x.Day <= nowLocal.Date)
            .GroupBy(x => x.Day)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Bytes));

        return Enumerable.Range(0, days)
            .Select(i => start.AddDays(i))
            .Select(d => new DayTotal(d, byDay.GetValueOrDefault(d)))
            .ToList();
    }

    public static long Total(IEnumerable<CleanEntry> entries) => entries.Sum(e => e.Bytes);
}
