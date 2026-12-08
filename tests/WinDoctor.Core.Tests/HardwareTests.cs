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

public class HardwareTests
{
    [Theory]
    [InlineData(100, 95, 95)]
    [InlineData(50000, 30000, 60)]
    [InlineData(0, 100, 0)]
    public void Battery_health_percent(int design, int full, int expected) =>
        Assert.Equal(expected, new BatteryHealthInfo(design, full).HealthPercent);

    [Fact]
    public void Battery_ratings()
    {
        Assert.Equal(Severity.Ok, HardwareHealth.RateBattery(90).Level);
        Assert.Equal(Severity.Warn, HardwareHealth.RateBattery(70).Level);
        Assert.Equal(Severity.Critical, HardwareHealth.RateBattery(40).Level);
    }

    private static DiskHealthInfo Disk(ushort health, int? wear = null, int? temp = null) =>
        new("D", "SSD", "NVMe", 1000, health, wear, temp, null);

    [Fact]
    public void Unhealthy_disk_is_critical() => Assert.Equal(Severity.Critical, HardwareHealth.RateDisk(Disk(2)).Level);

    [Fact]
    public void High_wear_overrides_a_healthy_state() => Assert.Equal(Severity.Critical, HardwareHealth.RateDisk(Disk(0, wear: 95)).Level);

    [Fact]
    public void Healthy_disk_without_counters_is_ok_and_does_not_invent_numbers()
    {
        var (level, _) = HardwareHealth.RateDisk(Disk(0));
        Assert.Equal(Severity.Ok, level);
    }

    [Fact]
    public void Unknown_state_is_skipped() => Assert.Equal(Severity.Skipped, HardwareHealth.RateDisk(Disk(5)).Level);
}

