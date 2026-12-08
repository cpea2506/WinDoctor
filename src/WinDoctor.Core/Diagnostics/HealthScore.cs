using WinDoctor.Core.Models;

namespace WinDoctor.Core.Diagnostics;

public sealed record HealthScoreResult(int Score, Severity Level, string Headline, string Verdict);

/// <summary>
/// One 0-100 number for the Overview hero. It is derived only from real signals: the live verdict
/// and the latest check results. Pure, so it is unit tested.
/// </summary>
public static class HealthScore
{
    public const int CriticalCheckPenalty = 18;
    public const int WarnCheckPenalty = 6;
    public const int LiveCriticalPenalty = 20;
    public const int LiveWarnPenalty = 8;

    public static HealthScoreResult Compute(Severity live, IReadOnlyList<CheckResult>? checks)
    {
        var score = 100;
        int crit = 0, warn = 0;

        if (checks != null)
        {
            crit = checks.Count(c => c.Severity == Severity.Critical);
            warn = checks.Count(c => c.Severity == Severity.Warn);
            score -= crit * CriticalCheckPenalty + warn * WarnCheckPenalty;
        }

        score -= live switch { Severity.Critical => LiveCriticalPenalty, Severity.Warn => LiveWarnPenalty, _ => 0 };
        score = Math.Clamp(score, 0, 100);

        Severity level = crit > 0 || live == Severity.Critical || score < 50 ? Severity.Critical
            : warn > 0 || live == Severity.Warn || score < 85 ? Severity.Warn
            : Severity.Ok;

        var headline = level switch
        {
            Severity.Critical => "Needs attention",
            Severity.Warn => "Mostly fine",
            _ => "Healthy",
        };

        string verdict;

        if (checks == null)
        {
            verdict = level == Severity.Ok
                ? "Nothing is slowing your PC right now. Run a scan to check the deeper things."
                : "Your PC is under load right now. Run a scan to see what else needs attention.";
        }
        else if (crit + warn == 0)
        {
            verdict = level == Severity.Ok
                ? $"All {checks.Count(c => c.Severity != Severity.Skipped)} checks passed."
                : "Checks passed, but your PC is busy right now.";
        }
        else
        {
            verdict = $"{Plural(crit, "critical issue")} and {Plural(warn, "warning")} found. Review them in Checks.";
        }

        return new HealthScoreResult(score, level, headline, verdict);
    }

    private static string Plural(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";
}
