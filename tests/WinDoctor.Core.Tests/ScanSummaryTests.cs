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

public class ScanSummaryTests
{
    private static CheckResult R(Severity s, string t = "T") => new("x", t, s, "s");

    [Fact]
    public void Clean_scan_stays_quiet() => Assert.False(ScanSummary.Build([R(Severity.Ok), R(Severity.Skipped)]).ShouldNotify);

    [Fact]
    public void Problems_notify_and_name_the_worst()
    {
        var s = ScanSummary.Build([R(Severity.Warn, "Updates"), R(Severity.Critical, "Disk health")]);
        Assert.True(s.ShouldNotify);
        Assert.Equal(Severity.Critical, s.Level);
        Assert.Contains("Disk health", s.Message);
    }
}

