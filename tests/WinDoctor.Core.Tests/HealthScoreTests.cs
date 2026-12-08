using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;
using WinDoctor.Core.Search;
using WinDoctor.Core.Settings;
using Xunit;

namespace WinDoctor.Core.Tests;

public class HealthScoreTests
{
    private static CheckResult R(Severity s) => new("x", "x", s, "x");

    [Fact]
    public void No_checks_and_calm_machine_is_healthy()
    {
        var r = HealthScore.Compute(Severity.Ok, null);
        Assert.Equal(100, r.Score.Value);
        Assert.Equal(Severity.Ok, r.Level);
    }

    [Fact]
    public void Critical_check_lowers_score_and_level()
    {
        var r = HealthScore.Compute(Severity.Ok, [R(Severity.Critical), R(Severity.Ok)]);
        Assert.Equal(100 - HealthScore.CriticalCheckPenalty, r.Score.Value);
        Assert.Equal(Severity.Critical, r.Level);
        Assert.Contains("1 critical issue", r.Verdict);
    }

    [Fact]
    public void Warnings_make_it_warn_not_critical()
    {
        var r = HealthScore.Compute(Severity.Ok, [R(Severity.Warn), R(Severity.Warn)]);
        Assert.Equal(Severity.Warn, r.Level);
        Assert.Equal(100 - 2 * HealthScore.WarnCheckPenalty, r.Score.Value);
    }

    [Fact]
    public void Live_critical_alone_is_critical()
    {
        Assert.Equal(Severity.Critical, HealthScore.Compute(Severity.Critical, null).Level);
    }

    [Fact]
    public void Score_never_leaves_0_to_100()
    {
        var many = Enumerable.Repeat(R(Severity.Critical), 20).ToList();
        Assert.Equal(0, HealthScore.Compute(Severity.Critical, many).Score.Value);
    }

    [Fact]
    public void Skipped_checks_do_not_count_against_the_score()
    {
        Assert.Equal(100, HealthScore.Compute(Severity.Ok, [R(Severity.Skipped), R(Severity.Ok)]).Score.Value);
    }
}
