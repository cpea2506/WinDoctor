using WinDoctor.Core.Audit;
using WinDoctor.Core.Models;
using WinDoctor.Core.Restore;
using Xunit;

namespace WinDoctor.Core.Tests;

public class UndoLogTests
{
    private static string Temp() => Path.Combine(Path.GetTempPath(), "windoctor-undo-" + Guid.NewGuid().ToString("N") + ".json");

    [Fact]
    public void Add_load_remove_round_trip()
    {
        var p = Temp();

        try
        {
            var r = new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Automatic", DateTime.UtcNow);
            Assert.True(UndoLog.Add(r, p));
            Assert.Single(UndoLog.Load(p));
            Assert.True(UndoLog.Remove(r, p));
            Assert.Empty(UndoLog.Load(p));
        }
        finally
        {
            File.Delete(p);
        }
    }

    [Fact]
    public void The_first_record_wins_so_undo_restores_the_original_state()
    {
        var p = Temp();

        try
        {
            UndoLog.Add(new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Automatic", DateTime.UtcNow), p);
            UndoLog.Add(new UndoRecord(AuditKind.Service, "Foo", "", "Foo", "Disabled", DateTime.UtcNow), p);
            Assert.Equal("Automatic", Assert.Single(UndoLog.Load(p)).PreviousStart);
        }
        finally
        {
            File.Delete(p);
        }
    }

    [Fact]
    public void Corrupt_log_reads_as_empty()
    {
        var p = Temp();

        try
        {
            File.WriteAllText(p, "{{");
            Assert.Empty(UndoLog.Load(p));
        }
        finally
        {
            File.Delete(p);
        }
    }
}
