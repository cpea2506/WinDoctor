using WinDoctor.Core.Boot;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Crashes;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Duplicates;
using WinDoctor.Core.Hardware;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ReportHeadlineTests
{
    [Fact]
    public void Html_report_includes_the_headline_and_encodes_it()
    {
        var html = ReportWriter.ToHtml([], DateTime.Now, "PC", "Windows", new ReportWriter.Headline(new Percent(92), "Healthy <b>", "All good.", 2048));
        Assert.Contains("92 / 100", html);
        Assert.Contains("Healthy &lt;b&gt;", html);
        Assert.Contains("2 KB", html);
    }

    [Fact]
    public void Html_report_without_headline_still_works() =>
        Assert.Contains("WinDoctor report", ReportWriter.ToHtml([], DateTime.Now, "PC", "Windows"));
}
