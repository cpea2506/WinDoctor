using System.Text.Json;
using WinDoctor.Core.Apps;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;
using Xunit;

namespace WinDoctor.Core.Tests;

public class AppsTests
{
    [Theory]
    [InlineData("App", "x.exe", false, false, true)]
    [InlineData("", "x.exe", false, false, false)]
    [InlineData("App", null, false, false, false)]
    [InlineData("App", "x.exe", true, false, false)]   // system component
    [InlineData("App", "x.exe", false, true, false)]   // update / patch
    public void Should_include(string? name, string? un, bool sys, bool upd, bool expected) =>
        Assert.Equal(expected, InstalledApps.ShouldInclude(name, un, sys, upd));

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\unins000.exe\" /SILENT", "C:\\Program Files\\App\\unins000.exe", "/SILENT")]
    [InlineData("MsiExec.exe /X{ABC-123}", "MsiExec.exe", "/X{ABC-123}")]
    [InlineData("C:\\Apps\\un.exe --remove all", "C:\\Apps\\un.exe", "--remove all")]
    [InlineData("setup", "setup", "")]
    public void Split_command(string cmd, string file, string args) =>
        Assert.Equal((file, args), InstalledApps.SplitCommand(cmd));

    [Fact]
    public void Split_command_does_not_pass_a_shell_metacharacter_to_the_file()
    {
        var (file, args) = InstalledApps.SplitCommand("C:\\a\\b.exe & calc.exe");
        Assert.Equal("C:\\a\\b.exe", file);   // the rest is only ever an argument string, never run by a shell
        Assert.Equal("& calc.exe", args);
    }

    [Fact]
    public void Scan_runs_here() => Assert.NotNull(InstalledApps.Scan());
}

