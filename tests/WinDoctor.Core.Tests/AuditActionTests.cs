using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Restore;
using Xunit;

namespace WinDoctor.Core.Tests;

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

