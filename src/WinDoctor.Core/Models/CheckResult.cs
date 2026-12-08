namespace WinDoctor.Core.Models;

public enum Severity
{
    Ok,
    Warn,
    Critical,
    Skipped,
}

/// <summary>Outcome of one doctor check: a status, a one-line summary, raw detail and an optional remedy.</summary>
public sealed record CheckResult(
    string Id,
    string Title,
    Severity Severity,
    string Summary,
    string Detail = "",
    string? Remedy = null)
{
    /// <summary>Raw output is capped so a noisy tool cannot bloat the UI.</summary>
    public const int MaxDetailLength = 4000;

    public static string Cap(string text) =>
        text.Length <= MaxDetailLength ? text : text[..MaxDetailLength] + "…";
}
