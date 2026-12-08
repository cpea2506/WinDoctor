using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Restore;
using Xunit;

namespace WinDoctor.Core.Tests;

public class AuditRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc);

    private static AuditEntry E(string command, bool missing = false, bool? signed = true, DateTime? added = null, string runsAs = "User", AuditKind kind = AuditKind.Task) =>
        new(kind, "Job", @"\Vendor\", "Job", command, runsAs, true, "Auto", added, missing, signed, "Vendor");

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" /silent", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Tools\\run.exe --x 1", "C:\\Tools\\run.exe")]
    [InlineData("C:\\Program Files\\App\\a.exe /s", "C:\\Program Files\\App\\a.exe")]
    [InlineData("", null)]
    public void Program_is_extracted_from_a_command(string cmd, string? expected) => Assert.Equal(expected, AuditRules.ExtractProgram(cmd));

    [Fact]
    public void A_normal_signed_task_is_ok() => Assert.Equal(Severity.Ok, AuditRules.Evaluate(E(@"C:\Program Files\App\app.exe"), Now).Level);

    [Fact]
    public void Missing_binary_warns() => Assert.Equal(Severity.Warn, AuditRules.Evaluate(E(@"C:\Gone\x.exe", missing: true), Now).Level);

    [Fact]
    public void Temp_folder_location_warns() =>
        Assert.Equal(Severity.Warn, AuditRules.Evaluate(E(@"C:\Users\me\AppData\Local\Temp\x.exe"), Now).Level);

    [Fact]
    public void Unsigned_alone_is_noted_but_not_a_warning()
    {
        var f = AuditRules.Evaluate(E(@"C:\Program Files\App\a.exe", signed: false), Now);
        Assert.Equal(Severity.Ok, f.Level);
        Assert.Single(f.Reasons);
    }

    [Fact]
    public void New_unsigned_system_task_warns() =>
        Assert.Equal(Severity.Warn, AuditRules.Evaluate(E(@"C:\Program Files\App\a.exe", signed: false, added: Now.AddDays(-3), runsAs: "SYSTEM"), Now).Level);

    [Fact]
    public void Rank_puts_warnings_first()
    {
        var ranked = AuditRules.Rank([E(@"C:\ok\a.exe"), E(@"C:\x.exe", missing: true)], Now);
        Assert.Equal(Severity.Warn, ranked[0].Level);
    }

    [Fact]
    public void Microsoft_company_is_recognised() => Assert.True(AuditRules.IsMicrosoft("Microsoft Corporation", @"C:\x.exe"));

    [Fact]
    public void Tasks_json_skips_microsoft_paths_and_parses_the_rest()
    {
        string json = """
            [{"Name":"Updater","Path":"\\Vendor\\","State":"Ready","UserId":"SYSTEM","Date":"2026-12-01T10:00:00","Execute":"C:\\no\\such\\up.exe","Arguments":"/check"},
             {"Name":"Core","Path":"\\Microsoft\\Windows\\X\\","State":"Ready","UserId":"SYSTEM","Date":"","Execute":"C:\\Windows\\a.exe","Arguments":""}]
            """;
        var list = SystemAuditReader.ParseTasks(json);
        var t = Assert.Single(list);
        Assert.Equal("Updater", t.Id);
        Assert.True(t.BinaryMissing);
        Assert.True(t.IsEnabled);
    }

    [Fact]
    public void Single_object_json_and_garbage_are_handled()
    {
        Assert.Single(SystemAuditReader.ParseTasks("""{"Name":"One","Path":"\\V\\","State":"Disabled","UserId":"me","Date":"","Execute":"","Arguments":""}"""));
        Assert.Empty(SystemAuditReader.ParseTasks("not json"));
        Assert.Empty(SystemAuditReader.ParseTasks(""));
    }
}

