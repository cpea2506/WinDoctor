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

public class SlownessTests
{
    private static HealthSnapshot Snap(
        double mem = 40, double free = 50, bool saver = false, int days = 1, params ProcessSample[] procs) =>
        new(10, mem, 0, 0, free, saver, TimeSpan.FromDays(days), procs);

    [Fact]
    public void Healthy_machine_has_no_causes() =>
        Assert.Empty(SlownessAnalyzer.Analyze(Snap()));

    [Fact]
    public void Disk_under_10_percent_is_high()
    {
        var c = SlownessAnalyzer.Analyze(Snap(free: 8)).Single();
        Assert.Equal(Confidence.High, c.Confidence);
    }

    [Fact]
    public void Critical_memory_is_high_and_verdict_critical()
    {
        var s = Snap(mem: 97);
        var causes = SlownessAnalyzer.Analyze(s);
        Assert.Equal(Confidence.High, causes.Single().Confidence);
        Assert.Equal(Severity.Critical, SlownessAnalyzer.Verdict(s, causes));
    }

    [Fact]
    public void Busy_background_job_is_low()
    {
        var c = SlownessAnalyzer.Analyze(Snap(procs: new ProcessSample("MsMpEng", 1, 45, 0))).Single();
        Assert.Equal(Confidence.Low, c.Confidence);
    }

    [Fact]
    public void Hot_user_process_is_medium_and_system_ignored()
    {
        var causes = SlownessAnalyzer.Analyze(Snap(procs: [new ProcessSample("chrome", 2, 90, 0), new ProcessSample("System", 4, 95, 0)]));
        Assert.Equal("chrome is using a lot of CPU", causes.Single().Title);
        Assert.Equal(Confidence.Medium, causes.Single().Confidence);
    }

    [Fact]
    public void Causes_sorted_by_confidence()
    {
        var causes = SlownessAnalyzer.Analyze(Snap(free: 5, saver: true, days: 20));
        Assert.Equal(Confidence.High, causes[0].Confidence);
        Assert.Equal(Confidence.Low, causes[^1].Confidence);
    }
}
