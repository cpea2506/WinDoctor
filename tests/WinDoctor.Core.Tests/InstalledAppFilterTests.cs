using WinDoctor.Core.Apps;
using WinDoctor.Core.Reports;
using Xunit;

namespace WinDoctor.Core.Tests;

public class InstalledAppFilterTests
{
    private static readonly InstalledApp[] Apps =
    [
        new("Git", "The Git Development Community", "2.40", 0, "u1"),
        new("Visual Studio Code", "Microsoft Corporation", "1.9", 0, "u2"),
        new("Notepad++", "Don HO", "8", 0, "u3"),
    ];

    [Fact]
    public void Empty_search_keeps_everything() => Assert.Equal(3, InstalledApps.Filter(Apps, "  ").Count);

    [Fact]
    public void Search_matches_name_or_publisher_in_any_case()
    {
        Assert.Equal(["Git"], InstalledApps.Filter(Apps, "git").Select(a => a.Name).ToArray());
        Assert.Equal(["Visual Studio Code"], InstalledApps.Filter(Apps, "MICROSOFT").Select(a => a.Name).ToArray());
    }

    [Fact]
    public void No_match_gives_an_empty_list() => Assert.Empty(InstalledApps.Filter(Apps, "zzzz"));
}

