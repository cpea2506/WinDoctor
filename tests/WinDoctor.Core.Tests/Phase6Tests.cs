using System.Text.Json;
using WinDoctor.Core.Apps;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using Xunit;

namespace WinDoctor.Core.Tests;

public class WindowsExtraCheckTests
{
    [Theory]
    [InlineData(50000, 48000, Severity.Ok)]
    [InlineData(50000, 25000, Severity.Warn)]   // 50% wear
    [InlineData(0, 25000, Severity.Skipped)]
    [InlineData(50000, 0, Severity.Skipped)]
    public void Battery(long design, long full, Severity expected) =>
        Assert.Equal(expected, new BatteryCheck().Evaluate(design, full).Severity);

    [Fact]
    public void Battery_full_charge_above_design_is_not_negative_wear()
    {
        var r = new BatteryCheck().Evaluate(50000, 52000);
        Assert.Equal(Severity.Ok, r.Severity);
        Assert.Contains("100%", r.Summary);
    }

    [Fact]
    public void Services()
    {
        Assert.Equal(Severity.Ok, new ServicesCheck().Evaluate([]).Severity);
        Assert.Equal(Severity.Warn, new ServicesCheck().Evaluate(["Foo (error 1)"]).Severity);
    }

    [Fact]
    public void Hosts_parsing_ignores_comments_and_blank_lines()
    {
        var e = NetworkConfigCheck.ParseHosts("# header\r\n127.0.0.1 localhost # self\r\n\r\n10.0.0.5\tapp.local api.local\r\nbadline\r\n");
        Assert.Equal(2, e.Count);
        Assert.Equal(["app.local", "api.local"], e[1].Hosts);
    }

    [Fact]
    public void Only_real_address_entries_count_as_redirects()
    {
        var e = NetworkConfigCheck.ParseHosts("127.0.0.1 localhost\n0.0.0.0 ads.example\n::1 localhost\n203.0.113.9 shop.example");
        var r = NetworkConfigCheck.Redirects(e);
        Assert.Single(r);
        Assert.Contains("shop.example", r[0]);
    }

    [Fact]
    public void Network_config()
    {
        var c = new NetworkConfigCheck();
        Assert.Equal(Severity.Ok, c.Evaluate(null, []).Severity);
        Assert.Equal(Severity.Warn, c.Evaluate("proxy:8080", []).Severity);
        Assert.Equal(Severity.Warn, c.Evaluate(null, ["1.2.3.4 x"]).Severity);
    }

    [Fact]
    public void Storage_warns_on_big_windows_old()
    {
        Assert.Equal(Severity.Warn, new StorageCheck().Evaluate(1, 1, 2L << 30).Severity);
        Assert.Equal(Severity.Ok, new StorageCheck().Evaluate(8L << 30, 4L << 30, 0).Severity);
    }

    [Fact]
    public void Wsl_disks()
    {
        var c = new WslDisksCheck();
        Assert.Equal(Severity.Ok, c.Evaluate([]).Severity);
        Assert.Equal(Severity.Ok, c.Evaluate([("a", 5L << 30)]).Severity);
        Assert.Equal(Severity.Warn, c.Evaluate([("a", 15L << 30), ("b", 10L << 30)]).Severity);
    }

    [Theory]
    [InlineData(null, Severity.Skipped)]
    [InlineData(0, Severity.Ok)]
    [InlineData(7, Severity.Ok)]
    [InlineData(8, Severity.Warn)]
    public void Defender_definitions(int? age, Severity expected) =>
        Assert.Equal(expected, new DefenderDefinitionsCheck().Evaluate(age).Severity);

    [Fact]
    public async Task All_checks_run_without_throwing_and_ids_are_unique()
    {
        Assert.Equal(DoctorChecks.All.Count, DoctorChecks.All.Select(c => c.Id).Distinct().Count());
        foreach (var c in DoctorChecks.All.Where(c => !c.IsSlow)) Assert.NotNull(await c.RunAsync());
    }
}

public class AppsTests
{
    [Theory]
    [InlineData("App", "x.exe", false, false, true)]
    [InlineData("", "x.exe", false, false, false)]
    [InlineData("App", null, false, false, false)]
    [InlineData("App", "x.exe", true, false, false)]   // system component
    [InlineData("App", "x.exe", false, true, false)]   // update / patch
    public void Should_include(string? name, string? un, bool sys, bool upd, bool expected) =>
        Assert.Equal(expected, InstalledApps.ShouldInclude(name, un, sys, upd));

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\unins000.exe\" /SILENT", "C:\\Program Files\\App\\unins000.exe", "/SILENT")]
    [InlineData("MsiExec.exe /X{ABC-123}", "MsiExec.exe", "/X{ABC-123}")]
    [InlineData("C:\\Apps\\un.exe --remove all", "C:\\Apps\\un.exe", "--remove all")]
    [InlineData("setup", "setup", "")]
    public void Split_command(string cmd, string file, string args) =>
        Assert.Equal((file, args), InstalledApps.SplitCommand(cmd));

    [Fact]
    public void Split_command_does_not_pass_a_shell_metacharacter_to_the_file()
    {
        var (file, args) = InstalledApps.SplitCommand("C:\\a\\b.exe & calc.exe");
        Assert.Equal("C:\\a\\b.exe", file);   // the rest is only ever an argument string, never run by a shell
        Assert.Equal("& calc.exe", args);
    }

    [Fact]
    public void Scan_runs_here() => Assert.NotNull(InstalledApps.Scan());
}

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
