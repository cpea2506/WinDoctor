using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wd-test-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string File(string rel, int bytes = 10, DateTime? when = null)
    {
        string p = System.IO.Path.Combine(Path, rel);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllBytes(p, new byte[bytes]);
        if (when is { } w) { System.IO.File.SetLastWriteTimeUtc(p, w); System.IO.File.SetLastAccessTimeUtc(p, w); System.IO.File.SetCreationTimeUtc(p, w); }
        return p;
    }
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

public class GuardTests
{
    [Fact]
    public void Cache_entry_inside_root_allowed()
    {
        using var d = new TempDir();
        Assert.Null(DeletionGuard.RejectCacheEntry(d.File("a.tmp"), [d.Path]));
    }

    [Fact]
    public void Root_itself_and_outside_rejected()
    {
        using var d = new TempDir();
        Assert.NotNull(DeletionGuard.RejectCacheEntry(d.Path, [d.Path]));
        Assert.NotNull(DeletionGuard.RejectCacheEntry(@"C:\Windows\System32\kernel32.dll", [d.Path]));
        Assert.NotNull(DeletionGuard.RejectCacheEntry(Path.Combine(d.Path, "..", "evil.txt"), [d.Path]));
    }

    [Fact]
    public void Sibling_with_same_prefix_rejected()
    {
        using var d = new TempDir();
        Assert.NotNull(DeletionGuard.RejectCacheEntry(d.Path + "-other\\x.txt", [d.Path]));
    }

    [Fact]
    public void User_file_rules()
    {
        using var d = new TempDir(); // acts as the profile
        string ok = d.File(@"Downloads\big.iso");
        Assert.Null(DeletionGuard.RejectUserFile(ok, d.Path));
        Assert.NotNull(DeletionGuard.RejectUserFile(Path.Combine(d.Path, "Downloads"), d.Path)); // known folder itself
        Assert.NotNull(DeletionGuard.RejectUserFile(d.File(@"AppData\Local\x.db"), d.Path));
        Assert.NotNull(DeletionGuard.RejectUserFile(@"C:\Windows\notepad.exe", d.Path));
        Assert.NotNull(DeletionGuard.RejectUserFile(Path.Combine(d.Path, @"Downloads\gone.bin"), d.Path));
    }
}

public class CleanTests
{
    [Fact]
    public async Task Scan_and_clean_removes_children_but_keeps_root()
    {
        using var d = new TempDir();
        d.File("a.tmp", 100); d.File(@"sub\b.tmp", 50);
        var target = new CleanTarget("t", "T", "", [d.Path]);

        var cand = CleanRules.Scan(target, _ => false);
        Assert.Equal(150, cand.Bytes);
        Assert.Equal(2, cand.Children.Count);

        var outcome = await Cleaner.CleanAsync([cand]);
        Assert.Equal(150, outcome.FreedBytes);
        Assert.Equal(0, outcome.Failed);
        Assert.True(Directory.Exists(d.Path));
        Assert.Empty(Directory.GetFileSystemEntries(d.Path));
    }

    [Fact]
    public void Running_blocker_skips_target()
    {
        using var d = new TempDir();
        d.File("x", 5);
        var cand = CleanRules.Scan(new CleanTarget("t", "T", "", [d.Path], false, ["chrome"]), n => n == "chrome");
        Assert.NotNull(cand.SkipReason);
        Assert.Empty(cand.Children);
    }

    [Fact]
    public async Task Locked_file_counts_as_failure_not_freed()
    {
        using var d = new TempDir();
        string f = d.File("locked.tmp", 40);
        var cand = CleanRules.Scan(new CleanTarget("t", "T", "", [d.Path]), _ => false);
        using var hold = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None);
        var outcome = await Cleaner.CleanAsync([cand]);
        Assert.Equal(1, outcome.Failed);
        Assert.Equal(0, outcome.FreedBytes);
    }

    [Fact]
    public async Task Tampered_child_outside_root_is_refused()
    {
        using var d = new TempDir(); using var other = new TempDir();
        string victim = other.File("keep.txt");
        var target = new CleanTarget("t", "T", "", [d.Path]);
        var cand = new CleanCandidate(target, [new ChildEntry(victim, 10, false)], null);
        var outcome = await Cleaner.CleanAsync([cand]);
        Assert.True(File.Exists(victim));
        Assert.Equal(0, outcome.Removed);
    }
}

public class DownloadsTests
{
    [Theory]
    [InlineData("setup.exe", DownloadKind.Installer)]
    [InlineData("pkg.MSIX", DownloadKind.Installer)]
    [InlineData("a.zip", DownloadKind.Archive)]
    [InlineData("notes.pdf", DownloadKind.Other)]
    public void Classify(string name, DownloadKind kind) => Assert.Equal(kind, DownloadsAudit.Classify(name));

    [Fact]
    public void Stale_after_90_days()
    {
        var now = DateTime.UtcNow;
        Assert.True(DownloadsAudit.IsStale(now.AddDays(-91), now));
        Assert.False(DownloadsAudit.IsStale(now.AddDays(-10), now));
    }

    [Fact]
    public void Scan_returns_only_old_finished_items()
    {
        using var d = new TempDir();
        var old = DateTime.UtcNow.AddDays(-200);
        d.File("old.exe", 20, old); d.File("new.exe", 20); d.File("old.crdownload", 20, old);
        var items = DownloadsAudit.Scan(d.Path);
        Assert.Equal("old.exe", items.Single().Name);
        Assert.Equal(DownloadKind.Installer, items[0].Kind);
    }
}

public class LargeOldTests
{
    [Fact]
    public void Finds_large_old_files_only()
    {
        using var d = new TempDir();
        var old = DateTime.UtcNow.AddDays(-400);
        d.File("big-old.bin", 2000, old); d.File("big-new.bin", 2000); d.File("small-old.bin", 10, old);
        var r = LargeOldFiles.Scan([d.Path], minBytes: 1000, minAgeDays: 180);
        Assert.Equal("big-old.bin", r.Single().Name);
    }
}
