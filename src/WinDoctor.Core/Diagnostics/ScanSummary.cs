using WinDoctor.Core.Models;

namespace WinDoctor.Core.Diagnostics;

/// <summary>
/// The text for the notification that follows a scheduled scan.
/// </summary>
public sealed record ScanSummaryResult(string Title, string Message, bool ShouldNotify, Severity Level);

/// <summary>
/// Builds the notification text for a finished scan.
/// </summary>
public static class ScanSummary
{
    /// <summary>
    /// A notification is shown only when something needs attention; a clean scan stays quiet.
    /// </summary>
    public static ScanSummaryResult Build(IReadOnlyList<CheckResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var crit = results.Where(r => r.Severity == Severity.Critical).ToList();
        var warn = results.Where(r => r.Severity == Severity.Warn).ToList();

        if (crit.Count + warn.Count == 0)
        {
            return new ScanSummaryResult("WinDoctor: all clear", $"{results.Count(r => r.Severity == Severity.Ok)} checks passed.", false, Severity.Ok);
        }

        var worst = crit.Concat(warn).Take(3).Select(r => r.Title);
        var counts = crit.Count > 0
            ? $"{crit.Count} critical, {warn.Count} warning"
            : $"{warn.Count} warning{(warn.Count == 1 ? "" : "s")}";

        return new ScanSummaryResult(
            crit.Count > 0 ? "WinDoctor: your PC needs attention" : "WinDoctor: something to look at",
            $"{counts}: {string.Join(", ", worst)}. Open WinDoctor to review.",
            true, crit.Count > 0 ? Severity.Critical : Severity.Warn);
    }
}
