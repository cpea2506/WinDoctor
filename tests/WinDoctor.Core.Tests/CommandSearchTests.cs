using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using WinDoctor.Core.Search;
using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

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

