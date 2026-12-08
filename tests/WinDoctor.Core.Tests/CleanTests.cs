using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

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

