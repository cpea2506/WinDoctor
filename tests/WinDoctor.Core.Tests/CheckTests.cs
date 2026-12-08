using System.ServiceProcess;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using Xunit;

namespace WinDoctor.Core.Tests;

public class CheckTests
{
    [Fact]
    public void Disk_unhealthy_is_critical() =>
        Assert.Equal(Severity.Critical, new DiskHealthCheck().Evaluate([("A", 0), ("B", 2)]).Severity);

    [Fact]
    public void Disk_all_healthy_is_ok() =>
        Assert.Equal(Severity.Ok, new DiskHealthCheck().Evaluate([("A", 0)]).Severity);

    [Fact]
    public void Disk_none_is_skipped() =>
        Assert.Equal(Severity.Skipped, new DiskHealthCheck().Evaluate([]).Severity);

    [Fact]
    public void Reboot_pending_warns() =>
        Assert.Equal(Severity.Warn, new PendingRebootCheck().Evaluate(["Windows Update"]).Severity);

    [Fact]
    public void Reboot_none_ok() =>
        Assert.Equal(Severity.Ok, new PendingRebootCheck().Evaluate([]).Severity);

    [Theory]
    [InlineData(ServiceControllerStatus.Running, ServiceStartMode.Automatic, Severity.Ok)]
    [InlineData(ServiceControllerStatus.Stopped, ServiceStartMode.Automatic, Severity.Warn)]
    [InlineData(ServiceControllerStatus.Stopped, ServiceStartMode.Disabled, Severity.Warn)]
    [InlineData(ServiceControllerStatus.Stopped, ServiceStartMode.Manual, Severity.Ok)]
    public void Search_service(ServiceControllerStatus st, ServiceStartMode sm, Severity expected) =>
        Assert.Equal(expected, new SearchServiceCheck().Evaluate(st, sm).Severity);

    [Fact]
    public void Uptime_over_14_days_warns() =>
        Assert.Equal(Severity.Warn, new UptimeCheck().Evaluate(TimeSpan.FromDays(15)).Severity);

    [Fact]
    public void Uptime_short_ok() =>
        Assert.Equal(Severity.Ok, new UptimeCheck().Evaluate(TimeSpan.FromHours(5)).Severity);

    [Fact]
    public void Security_firewall_off_is_critical() =>
        Assert.Equal(Severity.Critical, new SecurityCheck().Evaluate(true, false, true).Severity);

    [Fact]
    public void Security_defender_off_warns() =>
        Assert.Equal(Severity.Warn, new SecurityCheck().Evaluate(false, true, true).Severity);

    [Fact]
    public void Security_all_on_ok() =>
        Assert.Equal(Severity.Ok, new SecurityCheck().Evaluate(true, true, true).Severity);
}

