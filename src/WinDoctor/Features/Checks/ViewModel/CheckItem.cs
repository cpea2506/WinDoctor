using WinDoctor.Core.Models;

namespace WinDoctor.Features.Checks;

/// <summary>
/// One check row, shaped for binding.
/// </summary>
public sealed class CheckItem
{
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

    public string Title { get; }
    public string Summary { get; }
    public string Detail { get; }
    public string Remedy { get; }
    public bool HasRemedy { get; }
    public bool HasDetail { get; }
    public bool HasNoDetail => !HasDetail;
    public string Glyph { get; }
    public string SeverityText { get; }
    public Severity Severity { get; }
}
