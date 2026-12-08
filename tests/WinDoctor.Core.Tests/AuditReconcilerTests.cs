using WinDoctor.Core.Audit;
using WinDoctor.Core.Boot;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class AuditReconcilerTests
{
    private static AuditEntry Task(string id, bool enabled) =>
        new(AuditKind.Task, id, @"\V\", id, "", "me", enabled, "", null, false, true, "");

    private static UndoRecord Rec(string id) => new(AuditKind.Task, id, @"\V\", id, "", DateTime.UtcNow);

    [Fact]
    public void A_disable_that_took_effect_keeps_its_undo_record()
    {
        var o = AuditReconciler.Reconcile(true, [Task("A", true)], [Task("A", false)], [Rec("A")]);
        Assert.Equal(1, o.Changed);
        Assert.Empty(o.RecordsToRemove);
    }

    [Fact]
    public void A_disable_that_failed_drops_its_undo_record()
    {
        var o = AuditReconciler.Reconcile(true, [Task("A", true)], [Task("A", true)], [Rec("A")]);
        Assert.Equal(0, o.Changed);
        Assert.Single(o.RecordsToRemove);
    }

    [Fact]
    public void A_finished_undo_removes_its_record()
    {
        var o = AuditReconciler.Reconcile(false, [Task("A", false)], [Task("A", true)], [Rec("A")]);
        Assert.Equal(1, o.Changed);
        Assert.Single(o.RecordsToRemove);
    }

    [Fact]
    public void An_item_that_vanished_counts_as_not_changed()
    {
        var o = AuditReconciler.Reconcile(true, [Task("A", true)], [], [Rec("A")]);
        Assert.Equal(0, o.Changed);
    }

    [Fact]
    public void Records_match_by_kind_id_and_path_ignoring_case() => Assert.True(Rec("A").Matches(Task("a", true)));
}

