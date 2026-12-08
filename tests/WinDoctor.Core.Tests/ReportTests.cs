using System.Text.Json;
using WinDoctor.Core.Apps;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ReportTests
{
    private static readonly CheckResult[] Sample =
    [
        new("a", "<b>Bad</b> & title", Severity.Warn, "Summary \"quoted\"", "line1\nline2", "Do <this>"),
        new("b", "Fine", Severity.Ok, "All good"),
    ];

    [Fact]
    public void Html_encodes_everything_and_leaves_no_raw_markup()
    {
        string html = ReportWriter.ToHtml(Sample, new DateTime(2026, 1, 2), "PC<1>", "Windows");
        Assert.DoesNotContain("<b>Bad</b>", html);
        Assert.Contains("&lt;b&gt;Bad&lt;/b&gt; &amp; title", html);
        Assert.Contains("PC&lt;1&gt;", html);
        Assert.Contains("Do &lt;this&gt;", html);
        Assert.StartsWith("<!doctype html>", html);
    }

    [Fact]
    public void Json_is_valid_and_counts_match()
    {
        using var doc = JsonDocument.Parse(ReportWriter.ToJson(Sample, new DateTime(2026, 1, 2), "PC", "Windows"));
        var s = doc.RootElement.GetProperty("summary");
        Assert.Equal(1, s.GetProperty("warnings").GetInt32());
        Assert.Equal(1, s.GetProperty("ok").GetInt32());
        Assert.Equal(2, doc.RootElement.GetProperty("checks").GetArrayLength());
    }
}

