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

public class AuditActionTests
{
    private static AuditEntry Task(string id, string path = @"\Vendor\") =>
        new(AuditKind.Task, id, path, id, "", "me", true, "", null, false, true, "");

    private static AuditEntry Svc(string id) => new(AuditKind.Service, id, "", id, "", "LocalSystem", true, "AutomaticDelayed", null, false, true, "");

    [Fact]
    public void Disable_task_script_is_quoted()
    {
        string s = AuditActions.DisableScript(Task("My Task"))!;
        Assert.Contains("Disable-ScheduledTask", s);
        Assert.Contains("'My Task'", s);
    }

    [Fact]
    public void Quotes_in_names_cannot_break_out_of_the_literal()
    {
        string s = AuditActions.DisableScript(Task("a'; Remove-Item C:\\ -Recurse; '"))!;
        Assert.Contains("''; Remove-Item", s); // the quote is doubled, so it stays inside the string
        Assert.DoesNotContain("-TaskName 'a'; Remove", s);
    }

    [Fact]
    public void Control_characters_are_rejected()
    {
        Assert.Null(AuditActions.DisableScript(Task("bad\nname")));
        Assert.Null(AuditActions.DisableScript(Task("")));
    }

    [Fact]
    public void Service_disable_and_undo_restore_the_original_start_type()
    {
        Assert.Contains("start= disabled", AuditActions.DisableScript(Svc("Foo"))!);
        var undo = new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "AutomaticDelayed", DateTime.UtcNow);
        Assert.Contains("start= delayed-auto", AuditActions.EnableScript(undo)!);
        Assert.Contains("start= demand", AuditActions.EnableScript(undo with { PreviousStart = "Manual" })!);
    }

    [Fact]
    public void Task_undo_enables_the_task() =>
        Assert.Contains("Enable-ScheduledTask", AuditActions.EnableScript(new UndoRecord(AuditKind.Task, "T", @"\V\", "T", "", DateTime.UtcNow))!);
}

public class UndoLogTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "windoctor-undo-" + Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public void Add_load_remove_round_trip()
    {
        string p = Temp();
        try
        {
            var r = new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Automatic", DateTime.UtcNow);
            Assert.True(UndoLog.Add(r, p));
            Assert.Single(UndoLog.Load(p));
            Assert.True(UndoLog.Remove(r, p));
            Assert.Empty(UndoLog.Load(p));
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void The_first_record_wins_so_undo_restores_the_original_state()
    {
        string p = Temp();
        try
        {
            UndoLog.Add(new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Automatic", DateTime.UtcNow), p);
            UndoLog.Add(new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Disabled", DateTime.UtcNow), p);
            Assert.Equal("Automatic", Assert.Single(UndoLog.Load(p)).PreviousStart);
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void Corrupt_log_reads_as_empty()
    {
        string p = Temp();
        try { File.WriteAllText(p, "{{"); Assert.Empty(UndoLog.Load(p)); }
        finally { File.Delete(p); }
    }
}

public class RestorePointTests
{
    [Fact]
    public void Parses_an_array_newest_first()
    {
        string json = """
            [{"Sequence":3,"Description":"Old","Type":"MODIFY_SETTINGS","Created":"2026-11-01T10:00:00.0000000+00:00"},
             {"Sequence":4,"Description":"New","Type":"APPLICATION_INSTALL","Created":"2026-12-01T10:00:00.0000000+00:00"}]
            """;
        var p = RestorePoints.ParseJson(json);
        Assert.Equal(2, p.Count);
        Assert.Equal("New", p[0].Description);
        Assert.Equal("App install", p[0].Type);
    }

    [Fact]
    public void A_single_object_and_bom_are_handled() =>
        Assert.Single(RestorePoints.ParseJson("\uFEFF{\"Sequence\":1,\"Description\":\"x\",\"Type\":\"\",\"Created\":\"2026-12-01T10:00:00\"}"));

    [Fact]
    public void Empty_or_garbage_means_no_points()
    {
        Assert.Empty(RestorePoints.ParseJson(""));
        Assert.Empty(RestorePoints.ParseJson("nope"));
    }

    [Theory]
    [InlineData("WinDoctor 2026-12-08 22:00", true)]
    [InlineData("x'; calc; '", false)]
    [InlineData("", false)]
    public void Descriptions_are_plain_text_only(string d, bool ok) => Assert.Equal(ok, RestorePoints.IsSafeDescription(d));
}
