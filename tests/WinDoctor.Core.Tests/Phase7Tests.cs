using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using WinDoctor.Core.Search;
using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

public class HealthScoreTests
{
    private static CheckResult R(Severity s) => new("x", "x", s, "x");

    [Fact]
    public void No_checks_and_calm_machine_is_healthy()
    {
        var r = HealthScore.Compute(Severity.Ok, null);
        Assert.Equal(100, r.Score);
        Assert.Equal(Severity.Ok, r.Level);
    }

    [Fact]
    public void Critical_check_lowers_score_and_level()
    {
        var r = HealthScore.Compute(Severity.Ok, [R(Severity.Critical), R(Severity.Ok)]);
        Assert.Equal(100 - HealthScore.CriticalCheckPenalty, r.Score);
        Assert.Equal(Severity.Critical, r.Level);
        Assert.Contains("1 critical issue", r.Verdict);
    }

    [Fact]
    public void Warnings_make_it_warn_not_critical()
    {
        var r = HealthScore.Compute(Severity.Ok, [R(Severity.Warn), R(Severity.Warn)]);
        Assert.Equal(Severity.Warn, r.Level);
        Assert.Equal(100 - 2 * HealthScore.WarnCheckPenalty, r.Score);
    }

    [Fact]
    public void Live_critical_alone_is_critical()
    {
        Assert.Equal(Severity.Critical, HealthScore.Compute(Severity.Critical, null).Level);
    }

    [Fact]
    public void Score_never_leaves_0_to_100()
    {
        var many = Enumerable.Repeat(R(Severity.Critical), 20).ToList();
        Assert.Equal(0, HealthScore.Compute(Severity.Critical, many).Score);
    }

    [Fact]
    public void Skipped_checks_do_not_count_against_the_score()
    {
        Assert.Equal(100, HealthScore.Compute(Severity.Ok, [R(Severity.Skipped), R(Severity.Ok)]).Score);
    }
}

public class CleanHistoryTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "windoctor-hist-" + Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public void Add_and_load_round_trip()
    {
        string p = Temp();
        try
        {
            Assert.True(CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 1000, 2, "Clean"), p));
            var all = CleanHistory.Load(p);
            Assert.Single(all);
            Assert.Equal(1000, all[0].Bytes);
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void Zero_byte_cleanups_are_not_recorded()
    {
        string p = Temp();
        Assert.False(CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 0, 0, "Clean"), p));
        Assert.False(File.Exists(p));
    }

    [Fact]
    public void Corrupt_file_gives_empty_history()
    {
        string p = Temp();
        try
        {
            File.WriteAllText(p, "{not json");
            Assert.Empty(CleanHistory.Load(p));
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void PerDay_zero_fills_and_sums()
    {
        var now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Local);
        var entries = new[]
        {
            new CleanEntry(now.ToUniversalTime(), 100, 1, "a"),
            new CleanEntry(now.AddHours(-1).ToUniversalTime(), 50, 1, "b"),
            new CleanEntry(now.AddDays(-30).ToUniversalTime(), 999, 1, "old"),
        };
        var days = CleanHistory.PerDay(entries, now, 7);
        Assert.Equal(7, days.Count);
        Assert.Equal(150, days[^1].Bytes);
        Assert.Equal(0, days[0].Bytes);
    }

    [Fact]
    public void History_is_capped()
    {
        string p = Temp();
        try
        {
            for (int i = 0; i < CleanHistory.MaxEntries + 5; i++) CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 1, 1, "x"), p);
            Assert.Equal(CleanHistory.MaxEntries, CleanHistory.Load(p).Count);
        }
        finally { File.Delete(p); }
    }
}

public class CommandSearchTests
{
    [Fact]
    public void Empty_query_matches_everything() => Assert.True(CommandSearch.Score("", "Overview") > 0);

    [Fact]
    public void Prefix_beats_substring() =>
        Assert.True(CommandSearch.Score("sta", "Startup") > CommandSearch.Score("tar", "Startup"));

    [Fact]
    public void Every_word_must_match() => Assert.Equal(0, CommandSearch.Score("scan zebra", "Scan now", "run checks"));

    [Fact]
    public void Keywords_are_searched() => Assert.True(CommandSearch.Score("dark", "Theme: Night", "appearance dark mode") > 0);

    [Fact]
    public void Rank_orders_best_first_and_drops_non_matches()
    {
        var items = new[] { "Large and old", "Leftovers", "Apps" };
        var ranked = CommandSearch.Rank(items, "le", s => s, _ => "");
        Assert.Equal(["Leftovers"], ranked);
    }
}

public class ScheduleTests
{
    [Fact]
    public void Off_is_never_due() => Assert.False(new AppSettings { ScheduledScan = "Off" }.ScheduledScanDue(DateTime.UtcNow));

    [Fact]
    public void Daily_is_due_after_24_hours_only()
    {
        var now = DateTime.UtcNow;
        var s = new AppSettings { ScheduledScan = "Daily", LastScheduledScanUtc = now.AddHours(-23) };
        Assert.False(s.ScheduledScanDue(now));
        s.LastScheduledScanUtc = now.AddHours(-25);
        Assert.True(s.ScheduledScanDue(now));
    }

    [Fact]
    public void Weekly_needs_seven_days() =>
        Assert.False(new AppSettings { ScheduledScan = "Weekly", LastScheduledScanUtc = DateTime.UtcNow.AddDays(-6) }.ScheduledScanDue(DateTime.UtcNow));
}
