using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using WinDoctor.Core.Search;
using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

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
        s = s with { LastScheduledScanUtc = now.AddHours(-25) };
        Assert.True(s.ScheduledScanDue(now));
    }

    [Fact]
    public void Weekly_needs_seven_days() =>
        Assert.False(new AppSettings { ScheduledScan = "Weekly", LastScheduledScanUtc = DateTime.UtcNow.AddDays(-6) }.ScheduledScanDue(DateTime.UtcNow));
}
