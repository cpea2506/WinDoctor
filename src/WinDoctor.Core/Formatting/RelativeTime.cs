namespace WinDoctor.Core.Formatting;

public enum RelativeUnit { JustNow, Minutes, Hours, Days }

/// <summary>
/// How long ago something was, as a unit and a count. The UI turns this into a translated sentence.
/// </summary>
public readonly record struct RelativeAmount(RelativeUnit Unit, int Count);

public static class RelativeTime
{
    public static RelativeAmount Ago(TimeSpan d) =>
        d.TotalMinutes < 1 ? new(RelativeUnit.JustNow, 0)
        : d.TotalHours < 1 ? new(RelativeUnit.Minutes, (int)d.TotalMinutes)
        : d.TotalDays < 1 ? new(RelativeUnit.Hours, (int)d.TotalHours)
        : new(RelativeUnit.Days, (int)d.TotalDays);

    /// <summary>
    /// "1 d 3 h" style split used for uptime: whole days when there is at least one, otherwise hours and minutes.
    /// </summary>
    public static (int Days, int Hours, int Minutes) Uptime(TimeSpan t) =>
        t.TotalDays >= 1 ? ((int)t.TotalDays, t.Hours, 0) : (0, (int)t.TotalHours, t.Minutes);
}
