using WinDoctor.Core.Models;

namespace WinDoctor.Core.Diagnostics;

/// <summary>
/// The health score with its severity and wording.
/// </summary>
/// <param name="Score">The score from 0 to 100.</param>
/// <param name="Level">The overall severity.</param>
/// <param name="Headline">A short heading for the result.</param>
/// <param name="Verdict">A sentence explaining the result.</param>
public sealed record HealthScoreResult(Percent Score, Severity Level, string Headline, string Verdict);

/// <summary>
/// One 0-100 number for the Overview hero. It is derived only from real signals: the live verdict
/// and the latest check results. Pure, so it is unit tested.
/// </summary>
public static class HealthScore
{
    /// <summary>
    /// Points taken off for each critical check.
    /// </summary>
    public const int CriticalCheckPenalty = 18;

    /// <summary>
    /// Points taken off for each warning check.
    /// </summary>
    public const int WarnCheckPenalty = 6;

    /// <summary>
    /// Points taken off when the live status is critical.
    /// </summary>
    public const int LiveCriticalPenalty = 20;

    /// <summary>
    /// Points taken off when the live status is a warning.
    /// </summary>
    public const int LiveWarnPenalty = 8;

    /// <summary>
    /// Computes the health score from the live status and the check results.
    /// </summary>
    public static HealthScoreResult Compute(Severity live, IReadOnlyList<CheckResult>? checks)
    {
        var score = 100;
        int crit = 0, warn = 0;

        if (checks is not null)
        {
            crit = checks.Count(c => c.Severity == Severity.Critical);
            warn = checks.Count(c => c.Severity == Severity.Warn);
            score -= crit * CriticalCheckPenalty + warn * WarnCheckPenalty;
        }

        score -= live switch { Severity.Critical => LiveCriticalPenalty, Severity.Warn => LiveWarnPenalty, _ => 0 };
        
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

        if (checks is null)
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

        return new HealthScoreResult(Percent.Clamp(score), level, headline, verdict);
    }

    private static string Plural(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";
}
