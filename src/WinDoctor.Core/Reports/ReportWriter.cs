using System.Net;
using System.Text;
using System.Text.Json;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Reports;

/// <summary>
/// Writes check results as a shareable HTML or JSON file. Everything is encoded; nothing is executed.
/// </summary>
public static class ReportWriter
{
    /// <summary>
    /// Renders check results as a JSON report.
    /// </summary>
    public static string ToJson(IReadOnlyList<CheckResult> results, DateTime generated, string machine, string os) =>
        JsonSerializer.Serialize(new
        {
            tool = "WinDoctor",
            generated = generated.ToString("o"),
            machine,
            os,
            summary = new
            {
                ok = results.Count(r => r.Severity == Severity.Ok),
                warnings = results.Count(r => r.Severity == Severity.Warn),
                critical = results.Count(r => r.Severity == Severity.Critical),
                skipped = results.Count(r => r.Severity == Severity.Skipped),
            },
            checks = results.Select(r => new
            {
                id = r.Id,
                title = r.Title,
                status = r.Severity.ToString(),
                summary = r.Summary,
                detail = r.Detail,
                remedy = r.Remedy,
            }),
        }, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>
    /// Optional headline numbers placed at the top of the HTML report.
    /// </summary>
    public sealed record Headline(Percent Score, string Title, string Verdict, long FreedBytes);

    /// <summary>
    /// Renders check results as an HTML report.
    /// </summary>
    public static string ToHtml(IReadOnlyList<CheckResult> results, DateTime generated, string machine, string os) =>
        ToHtml(results, generated, machine, os, null);

    /// <summary>
    /// Renders check results as an HTML report with an optional headline.
    /// </summary>
    public static string ToHtml(IReadOnlyList<CheckResult> results, DateTime generated, string machine, string os, Headline? headline)
    {
        string E(string s) => WebUtility.HtmlEncode(s);
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.AppendLine("<title>WinDoctor report</title><style>");
        sb.AppendLine(":root{color-scheme:light dark;--bg:#fff;--fg:#1b1b1b;--card:#f6f6f6;--mut:#605e5c;--ok:#0f7b0f;--warn:#9d5d00;--crit:#c42b1c}");
        sb.AppendLine("@media(prefers-color-scheme:dark){:root{--bg:#202020;--fg:#fff;--card:#2b2b2b;--mut:#c8c6c4;--ok:#6ccb5f;--warn:#fce100;--crit:#ff99a4}}");
        sb.AppendLine("body{font:16px/1.5 'Segoe UI',system-ui,sans-serif;background:var(--bg);color:var(--fg);margin:0;padding:24px 16px}");
        sb.AppendLine("main{max-width:860px;margin:0 auto}h1{font-weight:600;margin:0 0 4px}.mut{color:var(--mut)}");
        sb.AppendLine(".c{background:var(--card);border-radius:8px;padding:12px 16px;margin:12px 0}.c h2{font-size:16px;margin:0}");
        sb.AppendLine(".s{font-weight:600}.Ok .s{color:var(--ok)}.Warn .s{color:var(--warn)}.Critical .s{color:var(--crit)}.Skipped .s{color:var(--mut)}");
        sb.AppendLine("pre{white-space:pre-wrap;margin:8px 0 0;font:13px Consolas,monospace}</style></head><body><main>");
        sb.AppendLine("<h1>WinDoctor report</h1>");
        sb.AppendLine($"<p class=\"mut\">{E(machine)} &middot; {E(os)} &middot; {E(generated.ToString("f"))}</p>");

        if (headline is not null)
        {
            sb.AppendLine($"<section class=\"c\"><h2>Health score: {headline.Score} / 100 &middot; {E(headline.Title)}</h2><div>{E(headline.Verdict)}</div>");

            if (headline.FreedBytes > 0)
            {
                sb.AppendLine($"<div class=\"mut\">Space freed with WinDoctor so far: {E(Cleaning.FileSize.Format(headline.FreedBytes))}</div>");
            }

            sb.AppendLine("</section>");
        }

        sb.AppendLine($"<p>{results.Count(r => r.Severity == Severity.Critical)} critical, {results.Count(r => r.Severity == Severity.Warn)} warning, {results.Count(r => r.Severity == Severity.Ok)} OK, {results.Count(r => r.Severity == Severity.Skipped)} skipped.</p>");

        foreach (var r in results.OrderByDescending(r => r.Severity is Severity.Critical ? 3 : r.Severity is Severity.Warn ? 2 : r.Severity is Severity.Ok ? 1 : 0))
        {
            sb.AppendLine($"<section class=\"c {r.Severity}\"><h2>{E(r.Title)} <span class=\"s\">{E(r.Severity.ToString())}</span></h2><div>{E(r.Summary)}</div>");

            if (r.Remedy is not null)
            {
                sb.AppendLine($"<div class=\"mut\">Fix: {E(r.Remedy)}</div>");
            }

            if (r.Detail.Length > 0)
            {
                sb.AppendLine($"<pre>{E(r.Detail)}</pre>");
            }

            sb.AppendLine("</section>");
        }

        sb.AppendLine("</main></body></html>");

        return sb.ToString();
    }
}
