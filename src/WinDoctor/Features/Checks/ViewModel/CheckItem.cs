using WinDoctor.Core.Models;

namespace WinDoctor.Features.Checks;

/// <summary>
/// One check row, shaped for binding.
/// </summary>
public sealed class CheckItem
{
    /// <summary>
    /// Shapes a check result for binding.
    /// </summary>
    public CheckItem(CheckResult r)
    {
        Title = r.Title;
        Summary = r.Summary;
        Detail = r.Detail;
        Remedy = r.Remedy ?? "";
        HasRemedy = r.Remedy is not null;
        HasDetail = r.Detail.Length > 0;
        (Glyph, SeverityText) = r.Severity switch
        {
            Severity.Ok => ("", "OK"),
            Severity.Warn => ("", Strings.Get("S_e9c4556335", "Warning")),
            Severity.Critical => ("", Strings.Get("S_04b7b26c8c", "Critical")),
            _ => ("", Strings.Get("Severity_skipped", "Skipped")),
        };
        Severity = r.Severity;
    }

    /// <summary>
    /// The name of the check.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The one-line outcome.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// The longer explanation; empty when there is none.
    /// </summary>
    public string Detail { get; }

    /// <summary>
    /// What the user can do about it; empty when there is nothing to do.
    /// </summary>
    public string Remedy { get; }

    /// <summary>
    /// Whether a remedy is available.
    /// </summary>
    public bool HasRemedy { get; }

    /// <summary>
    /// Whether there is a detail text.
    /// </summary>
    public bool HasDetail { get; }

    /// <summary>
    /// Whether there is no detail text.
    /// </summary>
    public bool HasNoDetail => !HasDetail;

    /// <summary>
    /// The status icon glyph.
    /// </summary>
    public string Glyph { get; }

    /// <summary>
    /// The severity as a readable word.
    /// </summary>
    public string SeverityText { get; }

    /// <summary>
    /// How serious the result is.
    /// </summary>
    public Severity Severity { get; }
}
