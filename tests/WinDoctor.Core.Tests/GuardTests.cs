using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Downloads;
using Xunit;

namespace WinDoctor.Core.Tests;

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

