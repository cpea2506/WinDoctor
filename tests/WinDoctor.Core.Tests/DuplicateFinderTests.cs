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

public class DuplicateFinderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "windoctor-dup-" + Guid.NewGuid().ToString("N"));

    public DuplicateFinderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Write(string name, byte[] data, DateTime? when = null)
    {
        var p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        if (when is not null)
        {
            File.SetLastWriteTimeUtc(p, when.Value);
        }

        return p;
    }

    private static byte[] Bytes(byte fill, int len = 2048) => Enumerable.Repeat(fill, len).ToArray();

    [Fact]
    public void Identical_files_are_found_and_the_oldest_is_the_keeper()
    {
        var old = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var copy = Write(@"sub\b.bin", Bytes(1), new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var scan = DuplicateFinder.Find([_dir], minBytes: 1);
        var set = Assert.Single(scan.Sets);
        Assert.Equal(old, set.Keeper.Path);
        Assert.Equal(copy, set.Extras.Single().Path);
        Assert.Equal(2048, set.ReclaimableBytes);
    }

    [Fact]
    public void Program_and_package_folders_are_skipped()
    {
        Write(@"project\node_modules\x\a.bin", Bytes(1));
        Write(@"project\node_modules\y\a.bin", Bytes(1));
        Write(@"Docs\WindowsPowerShell\Modules\m1\a.bin", Bytes(1));
        Write(@"Docs\WindowsPowerShell\Modules\m2\a.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Same_size_different_content_is_not_a_duplicate()
    {
        Write("a.bin", Bytes(1));
        Write("b.bin", Bytes(2));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Same_start_different_end_is_not_a_duplicate()
    {
        var big1 = new byte[200_000]; var big2 = new byte[200_000];
        big2[^1] = 9; // identical first 64 KB, different tail
        Write("a.bin", big1); Write("b.bin", big2);
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Files_below_the_minimum_are_ignored()
    {
        Write("a.bin", Bytes(1)); Write("b.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir], minBytes: 10_000).Sets);
    }

    [Fact]
    public void Overlapping_roots_do_not_make_a_file_its_own_duplicate()
    {
        Write("a.bin", Bytes(1));
        Assert.Empty(DuplicateFinder.Find([_dir, _dir], minBytes: 1).Sets);
    }

    [Fact]
    public void Selecting_every_copy_still_keeps_one()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        var (allowed, notes) = DuplicateFinder.EnforceKeeper(set, [a, b]);
        Assert.Single(allowed);
        Assert.Equal(b, allowed[0]); // the oldest (keeper) stays
        Assert.NotEmpty(notes);
    }

    [Fact]
    public void Selecting_only_extras_is_allowed_as_is()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        var (allowed, notes) = DuplicateFinder.EnforceKeeper(set, [b]);
        Assert.Equal([b], allowed);
        Assert.Empty(notes);
    }

    [Fact]
    public void A_keeper_that_vanished_is_never_assumed_to_exist()
    {
        var a = Write("a.bin", Bytes(1), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Write("b.bin", Bytes(1), new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var set = DuplicateFinder.Find([_dir], minBytes: 1).Sets;
        File.Delete(a); // the copy that was meant to stay is gone
        var (allowed, _) = DuplicateFinder.EnforceKeeper(set, [b]);
        Assert.Empty(allowed);
    }

    [Fact]
    public void Cancellation_is_honoured()
    {
        Write("a.bin", Bytes(1));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => DuplicateFinder.Find([_dir], minBytes: 1, ct: cts.Token));
    }
}
