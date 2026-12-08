namespace WinDoctor.Core.Models;

/// <summary>
/// How serious a check result is.
/// </summary>
public enum Severity
{
    /// <summary>
    /// The check passed.
    /// </summary>
    Ok,

    /// <summary>
    /// The check found something worth attention.
    /// </summary>
    Warn,

    /// <summary>
    /// The check found a serious problem.
    /// </summary>
    Critical,

    /// <summary>
    /// The check was not run.
    /// </summary>
    Skipped,
}

/// <summary>
/// Outcome of one doctor check: a status, a one-line summary, raw detail and an optional remedy.
/// </summary>
public sealed record CheckResult(
    string Id,
    string Title,
    Severity Severity,
    string Summary,
    string Detail = "",
    string? Remedy = null)
{
}
