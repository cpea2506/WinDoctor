using System.ServiceProcess;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using Xunit;

namespace WinDoctor.Core.Tests;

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

