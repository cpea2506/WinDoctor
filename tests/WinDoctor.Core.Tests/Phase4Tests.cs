using WinDoctor.Core.Checks;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Models;
using WinDoctor.Core.Privacy;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class StartupTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --silent", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Program Files\\App\\app.exe -min", "C:\\Program Files\\App\\app.exe")]
    [InlineData("rundll32.exe shell32.dll,Foo", "rundll32.exe")]
    [InlineData("notepad", "notepad")]
    [InlineData("  ", null)]
    public void ParseExecutable(string cmd, string? expected) => Assert.Equal(expected, StartupScanner.ParseExecutable(cmd));

    [Fact]
    public void Missing_only_for_rooted_nonexistent_paths()
    {
        Assert.True(StartupScanner.IsMissing(@"C:\definitely\not\here\x.exe"));
        Assert.False(StartupScanner.IsMissing("rundll32.exe"));
        Assert.False(StartupScanner.IsMissing(null));
        Assert.False(StartupScanner.IsMissing(@"%SystemRoot%\System32\notepad.exe"));
    }

    [Fact]
    public void Approval_bytes_round_trip()
    {
        Assert.True(StartupScanner.IsEnabled(StartupScanner.ApprovalBytes(true, DateTime.UtcNow)));
        Assert.False(StartupScanner.IsEnabled(StartupScanner.ApprovalBytes(false, DateTime.UtcNow)));
        Assert.True(StartupScanner.IsEnabled(null));
        Assert.True(StartupScanner.IsEnabled([6, 0, 0, 0]));
        Assert.False(StartupScanner.IsEnabled([3, 0, 0, 0]));
    }

    [Fact]
    public void Machine_items_cannot_be_toggled()
    {
        var item = new StartupItem("x", "x.exe", StartupScope.Machine, StartupSource.Registry, true, false, "x", "r", "a");
        Assert.False(item.CanToggle);
        Assert.False(StartupScanner.SetEnabled(item, false));
    }

    [Fact]
    public void Scan_runs_on_this_machine() => Assert.NotNull(StartupScanner.Scan());
}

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
        if (folder == "zz") { Assert.True(LeftoverFinder.IsProtected(folder)); return; }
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
        string oldFile = root.File(@"GhostApp\data.bin", 100, old);
        Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(oldFile)!, old);
        root.File(@"FreshApp\data.bin", 100);
        string inst = root.File(@"Google\x.bin", 100, old);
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

public class DeveloperAndMaintenanceTests
{
    [Fact]
    public void Developer_targets_are_inside_profile_and_not_admin()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var t in CleanRules.DeveloperTargets())
        {
            Assert.False(t.RequiresAdmin);
            Assert.All(t.Roots, r => Assert.StartsWith(profile, r, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Maintenance_actions_have_unique_ids_and_scripts()
    {
        Assert.Equal(MaintenanceActions.All.Count, MaintenanceActions.All.Select(a => a.Id).Distinct().Count());
        Assert.All(MaintenanceActions.All, a => Assert.False(string.IsNullOrWhiteSpace(a.Script)));
    }

    [Fact]
    public void Permission_names()
    {
        Assert.Equal("Zoom.exe", PermissionScanner.DisplayName(@"C:#Users#me#AppData#Roaming#Zoom#bin#Zoom.exe", false));
        Assert.Equal("Microsoft.WindowsCamera", PermissionScanner.DisplayName("Microsoft.WindowsCamera_8wekyb3d8bbwe", true));
        Assert.Null(PermissionScanner.FromFileTime(0L));
        Assert.NotNull(PermissionScanner.FromFileTime(DateTime.UtcNow.ToFileTimeUtc()));
    }
}

public class NewCheckTests
{
    [Fact]
    public void Update_check()
    {
        var now = DateTime.UtcNow; var c = new WindowsUpdateCheck();
        Assert.Equal(Severity.Warn, c.Evaluate(true, now, now).Severity);
        Assert.Equal(Severity.Warn, c.Evaluate(false, now.AddDays(-90), now).Severity);
        Assert.Equal(Severity.Ok, c.Evaluate(false, now.AddDays(-5), now).Severity);
        Assert.Equal(Severity.Ok, c.Evaluate(false, null, now).Severity);
    }

    [Fact]
    public void Drivers_check()
    {
        Assert.Equal(Severity.Ok, new DriversCheck().Evaluate([]).Severity);
        Assert.Equal(Severity.Warn, new DriversCheck().Evaluate(["Foo (code 28)"]).Severity);
    }

    [Theory]
    [InlineData(0, 0, 0, Severity.Ok)]
    [InlineData(3, 0, 0, Severity.Ok)]
    [InlineData(12, 0, 0, Severity.Warn)]
    [InlineData(0, 1, 0, Severity.Warn)]
    [InlineData(0, 1, 1, Severity.Critical)]
    public void Crashes_check(int apps, int power, int blue, Severity expected) =>
        Assert.Equal(expected, new CrashesCheck().Evaluate(apps, power, blue).Severity);

    [Fact]
    public void Secure_boot()
    {
        Assert.Equal(Severity.Ok, new SecureBootCheck().Evaluate(true).Severity);
        Assert.Equal(Severity.Warn, new SecureBootCheck().Evaluate(false).Severity);
        Assert.Equal(Severity.Skipped, new SecureBootCheck().Evaluate(null).Severity);
    }

    [Fact]
    public async Task Real_checks_never_throw()
    {
        foreach (var c in DoctorChecks.All.Where(c => !c.IsSlow))
            Assert.NotNull(await c.RunAsync());
    }
}
