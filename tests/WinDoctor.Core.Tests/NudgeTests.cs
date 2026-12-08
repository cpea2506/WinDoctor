using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Settings;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class NudgeTests
{
    private static HealthSnapshot Snap(double mem = 40, params ProcessSample[] procs) =>
        new(10, mem, 0, 0, 50, false, TimeSpan.FromHours(1), procs);

    [Fact]
    public void Memory_nudge_after_120s_then_cooldown()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        Assert.Empty(t.Observe(Snap(97), t0));
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(119)));
        Assert.Single(t.Observe(Snap(97), t0.AddSeconds(121)));
        Assert.Empty(t.Observe(Snap(97), t0.AddMinutes(10)));          // cooldown
        Assert.Single(t.Observe(Snap(97), t0.AddMinutes(33)));         // cooldown over
    }

    [Fact]
    public void Recovery_resets_the_clock()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        t.Observe(Snap(97), t0);
        t.Observe(Snap(50), t0.AddSeconds(60));                          // recovered
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(90)));            // clock restarted
        Assert.Empty(t.Observe(Snap(97), t0.AddSeconds(200)));           // only 110 s since restart
        Assert.Single(t.Observe(Snap(97), t0.AddSeconds(215)));
    }

    [Fact]
    public void Hot_process_nudges_but_system_idle_does_not()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;
        var hot = new[] { new ProcessSample("chrome", 1, 95, 0), new ProcessSample("System", 4, 99, 0) };
        t.Observe(Snap(40, hot), t0);
        var n = t.Observe(Snap(40, hot), t0.AddSeconds(130));
        Assert.Equal("cpu:chrome", n.Single().Key);
    }

    [Fact]
    public void Normal_load_never_nudges()
    {
        var t = new NudgeTracker(); var t0 = DateTime.UtcNow;

        for (var i = 0; i < 100; i++)
        {
            Assert.Empty(t.Observe(Snap(60, new ProcessSample("a", 1, 50, 0)), t0.AddSeconds(i * 10)));
        }
    }
}
