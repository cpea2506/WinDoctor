using WinDoctor.Core.Boot;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Crashes;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Duplicates;
using WinDoctor.Core.Hardware;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class CrashAnalyzerTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("The bugcheck was: 0x00000133 (0x0000000000000001, 0x1)", "0x00000133")]
    [InlineData("0x133", "0x00000133")]
    [InlineData("no code here", null)]
    [InlineData("0x00000000", null)]
    public void Bugcheck_code_is_parsed_and_padded(string text, string? expected) =>
        Assert.Equal(expected, CrashAnalyzer.ParseBugCheckCode(text));

    [Fact]
    public void Same_bugcheck_is_grouped_and_explained()
    {
        var groups = CrashAnalyzer.Group(
        [
            new CrashEvent(Now.AddDays(-1), CrashKind.BlueScreen, "Blue screen", "", "0x00000133"),
            new CrashEvent(Now.AddDays(-2), CrashKind.BlueScreen, "Blue screen", "", "0x00000133"),
            new CrashEvent(Now.AddDays(-3), CrashKind.BlueScreen, "Blue screen", "", "0x0000009F"),
        ], Now);
        Assert.Equal(2, groups.Count);
        var g = groups.Single(x => x.Key == "0x00000133");
        Assert.Equal(2, g.Count);
        Assert.Contains("DPC_WATCHDOG_VIOLATION", g.Title);
        Assert.Equal(Severity.Critical, g.Severity); // recent blue screen
    }

    [Fact]
    public void Unknown_bugcheck_says_so_honestly()
    {
        var g = CrashAnalyzer.Group([new CrashEvent(Now, CrashKind.BlueScreen, "Blue screen", "", "0x00000999")], Now).Single();
        Assert.Contains("no plain-language note", g.Explanation);
    }

    [Fact]
    public void App_crashes_group_by_app_and_use_the_module_hint()
    {
        var events = Enumerable.Range(0, 6).Select(i =>
            new CrashEvent(Now.AddHours(-i), CrashKind.AppCrash, "Foo.exe", "ntdll.dll", "0xc0000005")).ToList();
        var g = CrashAnalyzer.Group(events, Now).Single();
        Assert.Equal(6, g.Count);
        Assert.Equal(Severity.Warn, g.Severity);
        Assert.Contains("core Windows library", g.Explanation);
    }

    [Fact]
    public void A_single_old_app_crash_is_not_alarming()
    {
        var g = CrashAnalyzer.Group([new CrashEvent(Now.AddDays(-20), CrashKind.AppCrash, "Bar.exe", "bar.dll")], Now).Single();
        Assert.Equal(Severity.Ok, g.Severity);
    }

    [Fact]
    public void Serious_groups_sort_first()
    {
        var groups = CrashAnalyzer.Group(
        [
            new CrashEvent(Now, CrashKind.AppHang, "A.exe"),
            new CrashEvent(Now.AddDays(-5), CrashKind.BlueScreen, "Blue screen", "", "0x0000000A"),
        ], Now);
        Assert.Equal(CrashKind.BlueScreen, groups[0].Kind);
    }

    [Fact]
    public void No_events_gives_no_groups() => Assert.Empty(CrashAnalyzer.Group([], Now));
}

