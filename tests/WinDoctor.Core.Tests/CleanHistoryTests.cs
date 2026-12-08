using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using WinDoctor.Core.Search;
using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

public class CleanHistoryTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "windoctor-hist-" + Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public void Add_and_load_round_trip()
    {
        var p = Temp();

        try
        {
            Assert.True(CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 1000, 2, "Clean"), p));
            var all = CleanHistory.Load(p);
            Assert.Single(all);
            Assert.Equal(1000, all[0].Bytes);
        }
        finally
        {
            File.Delete(p);
        }
    }

    [Fact]
    public void Zero_byte_cleanups_are_not_recorded()
    {
        var p = Temp();
        Assert.False(CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 0, 0, "Clean"), p));
        Assert.False(File.Exists(p));
    }

    [Fact]
    public void Corrupt_file_gives_empty_history()
    {
        var p = Temp();

        try
        {
            File.WriteAllText(p, "{not json");
            Assert.Empty(CleanHistory.Load(p));
        }
        finally
        {
            File.Delete(p);
        }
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
        var p = Temp();

        try
        {
            for (var i = 0; i < CleanHistory.MaxEntries + 5; i++)
            {
                CleanHistory.Add(new CleanEntry(DateTime.UtcNow, 1, 1, "x"), p);
            }

            Assert.Equal(CleanHistory.MaxEntries, CleanHistory.Load(p).Count);
        }
        finally
        {
            File.Delete(p);
        }
    }
}
