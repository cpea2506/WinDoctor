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

public class WingetParseTests
{
    private const string Plain = "   - \r   \\ \r\nName                    Id                   Version   Available\r\n" +
        "--------------------------------------------------------------------------------\r\n" +
        "Claude Code             Anthropic.ClaudeCode 2.1.317   2.1.332\r\n" +
        "PowerShell 7.6.10.0-x64 Microsoft.PowerShell 7.6.10.0  7.7.0.0\r\n" +
        "2 upgrades available.\r\n";

    [Fact]
    public void Parses_rows_by_header_offsets_and_ignores_spinner_noise()
    {
        var p = WingetUpgrades.Parse(Plain);
        Assert.Equal(2, p.Count);
        Assert.Equal("Claude Code", p[0].Name);
        Assert.Equal("Anthropic.ClaudeCode", p[0].Id.Value);
        Assert.Equal("2.1.317", p[0].Version);
        Assert.Equal("2.1.332", p[0].Available);
        Assert.Equal("PowerShell 7.6.10.0-x64", p[1].Name);
    }

    [Fact]
    public void Source_column_and_explicit_targeting_table_are_handled()
    {
        var text = "Name       Id            Version Available Source\n" +
                      "-------------------------------------------------\n" +
                      "Git        Git.Git       2.40    2.50      winget\n" +
                      "1 upgrades available.\n" +
                      "The following packages have an upgrade available, but require explicit targeting for upgrade:\n" +
                      "Name       Id            Version Available Source\n" +
                      "-------------------------------------------------\n" +
                      "Tool       Vendor.Tool   Unknown 1.0       winget\n";
        var p = WingetUpgrades.Parse(text);
        Assert.Equal(2, p.Count);
        Assert.Equal("winget", p[0].Source);
        Assert.False(p[0].NeedsExplicitTarget);
        Assert.True(p[1].NeedsExplicitTarget);
        Assert.Equal("Unknown", p[1].Version);
    }

    [Fact]
    public void Nothing_to_upgrade_gives_an_empty_list() =>
        Assert.Empty(WingetUpgrades.Parse("No installed package found matching input criteria.\n"));

    [Theory]
    [InlineData("Git.Git", true)]
    [InlineData("Microsoft.VisualStudioCode", true)]
    [InlineData("a b", false)]
    [InlineData("x; rm -rf", false)]
    [InlineData("--source", false)]
    [InlineData("", false)]
    public void Only_plain_package_ids_are_accepted(string id, bool ok) => Assert.Equal(ok, WingetPackageId.TryCreate(id, out _));
}
