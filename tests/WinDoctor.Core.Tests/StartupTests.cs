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

