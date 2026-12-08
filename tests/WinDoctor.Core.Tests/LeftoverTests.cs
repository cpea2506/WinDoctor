using WinDoctor.Core.Checks;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Models;
using WinDoctor.Core.Privacy;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class LeftoverTests
{
    private static readonly HashSet<string> Installed = new() { "googlechrome", "google", "7zip", "igorpavlov" };

    [Theory]
    [InlineData("Google", true)]
    [InlineData("7-Zip", true)]
    [InlineData("OldGameStudio", false)]
    [InlineData("zz", true)] // too short to judge: treated as protected by IsProtected
    public void LooksInstalled(string folder, bool expected)
    {
        if (folder == "zz")
        {
            Assert.True(LeftoverFinder.IsProtected(folder));
            return;
        }
        Assert.Equal(expected, LeftoverFinder.LooksInstalled(folder, Installed));
    }

    [Theory]
    [InlineData("Microsoft", true)]
    [InlineData("Packages", true)]
    [InlineData("Package Cache", true)]
    [InlineData(".config", true)]
    [InlineData("WindowsApps", true)]
    [InlineData("SomeOldApp", false)]
    public void Protected(string name, bool expected) => Assert.Equal(expected, LeftoverFinder.IsProtected(name));

    [Fact]
    public void Scan_finds_old_unmatched_folder_only()
    {
        using var root = new TempDir();
        var old = DateTime.UtcNow.AddDays(-200);
        var oldFile = root.File(@"GhostApp\data.bin", 100, old);
        Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(oldFile)!, old);
        root.File(@"FreshApp\data.bin", 100);
        var inst = root.File(@"Google\x.bin", 100, old);
        Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(inst)!, old);

        var found = LeftoverFinder.Scan(roots: [root.Path], installed: Installed);
        Assert.Equal("GhostApp", found.Single().Name);
    }

    [Fact]
    public void Guard_allows_only_direct_children_of_roots()
    {
        using var root = new TempDir();
        root.File(@"Ghost\a.bin"); root.File(@"Ghost\deep\b.bin"); root.File(@"Microsoft\c.bin");
        Assert.Null(DeletionGuard.RejectLeftover(Path.Combine(root.Path, "Ghost"), [root.Path]));
        Assert.NotNull(DeletionGuard.RejectLeftover(Path.Combine(root.Path, @"Ghost\deep"), [root.Path]));
        Assert.NotNull(DeletionGuard.RejectLeftover(Path.Combine(root.Path, "Microsoft"), [root.Path]));
        Assert.NotNull(DeletionGuard.RejectLeftover(root.Path, [root.Path]));
        Assert.NotNull(DeletionGuard.RejectLeftover(@"C:\Windows", [root.Path]));
    }
}
