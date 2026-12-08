using WinDoctor.Core.Audit;
using Xunit;

namespace WinDoctor.Core.Tests;

public class RemovalBackupTests
{
    private static AuditEntry Task(string id) => new(AuditKind.Task, id, @"\Acme\", id, @"C:\a\a.exe", "me", false, "", null, true, null, "Acme", false);

    private static AuditEntry Service(string id) => new(AuditKind.Service, id, "", id, @"C:\a\a.exe", "LocalSystem", false, "Auto", null, true, null, "Acme", false);

    [Fact]
    public void A_folder_name_is_the_sortable_utc_time()
    {
        Assert.Equal("20261209-013852", RemovalBackup.FolderName(new DateTime(2026, 12, 9, 1, 38, 52, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData("20261209-013852", true)]
    [InlineData("20261209-013852-2", true)]
    [InlineData(@"..\x", false)]
    [InlineData("20261209-013852\\..", false)]
    [InlineData("", false)]
    public void Only_batch_folder_names_are_accepted_from_the_undo_log(string name, bool ok)
    {
        Assert.Equal(ok, RemovalBackup.IsFolderName(name));
    }

    [Fact]
    public void A_second_batch_in_the_same_second_gets_a_suffix()
    {
        var root = Path.Combine(Path.GetTempPath(), "windoctor-" + Guid.NewGuid().ToString("N"));
        var at = new DateTime(2026, 12, 9, 1, 38, 52, DateTimeKind.Utc);

        try
        {
            var first = RemovalBackup.NewFolder(root, at);
            Directory.CreateDirectory(first);
            var second = RemovalBackup.NewFolder(root, at);

            Assert.EndsWith("20261209-013852", first);
            Assert.EndsWith("20261209-013852-2", second);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void File_names_come_from_the_position_never_from_the_entry_text()
    {
        var plan = RemovalBackup.Plan([Task(@"..\..\evil"), Service("Svc'; x")]);

        Assert.Equal("task-001.xml", plan[0].BackupFile);
        Assert.Null(plan[0].RegFile);
        Assert.Equal("service-002.txt", plan[1].BackupFile);
        Assert.Equal("service-002.reg", plan[1].RegFile);
    }

    [Fact]
    public void The_manifest_survives_a_round_trip_through_a_folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "windoctor-" + Guid.NewGuid().ToString("N"));
        var at = new DateTime(2026, 12, 9, 1, 38, 52, DateTimeKind.Utc);
        var manifest = RemovalBackup.ToManifest(at, RemovalBackup.Plan([Task("A"), Service("B")]));

        try
        {
            Assert.True(RemovalBackup.SaveManifest(folder, manifest));
            var back = RemovalBackup.LoadManifest(folder)!;

            Assert.Equal(at, back.CreatedUtc);
            Assert.Equal(2, back.Items.Count);
            Assert.Equal(AuditKind.Task, back.Items[0].Kind);
            Assert.Equal(@"\Acme\", back.Items[0].Path);
            Assert.Equal("service-002.reg", back.Items[1].RegFile);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_missing_or_broken_manifest_reads_as_null()
    {
        Assert.Null(RemovalBackup.Deserialize("{ not json"));
        Assert.Null(RemovalBackup.LoadManifest(Path.Combine(Path.GetTempPath(), "windoctor-" + Guid.NewGuid().ToString("N"))));
    }

    [Fact]
    public void A_removal_record_does_not_match_the_live_entry_and_is_kept_apart_in_the_log()
    {
        var path = Path.Combine(Path.GetTempPath(), "windoctor-" + Guid.NewGuid().ToString("N") + ".json");
        var removed = new UndoRecord(AuditKind.Task, "A", @"\Acme\", "A", "", DateTime.UtcNow, "20261209-013852");
        var disabled = new UndoRecord(AuditKind.Task, "A", @"\Acme\", "A", "", DateTime.UtcNow);

        try
        {
            Assert.True(UndoLog.Add(disabled, path));
            Assert.True(UndoLog.Add(removed, path));

            Assert.Equal(2, UndoLog.Load(path).Count);
            Assert.False(removed.Matches(Task("A")));
            Assert.True(disabled.Matches(Task("A")));
            Assert.Equal("20261209-013852", UndoLog.Load(path).Single(r => r.BackupFolder is not null).BackupFolder);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
