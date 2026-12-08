using WinDoctor.Core.Audit;
using WinDoctor.Core.Boot;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class BootStartupMatchTests
{
    private static StartupItem Item(string name, string cmd, bool enabled = true, StartupScope scope = StartupScope.User) =>
        new(name, cmd, scope, StartupSource.Registry, enabled, false, name, "", "");

    private static readonly BootAppImpact App = new(DateTime.UtcNow, "Spotify", @"C:\Spotify\Spotify.exe", 9000, 6500);

    [Fact]
    public void Matches_by_program_file_name() =>
        Assert.True(BootAnalyzer.IsSwitchableInStartup(App, [Item("Music", @"""C:\Spotify\Spotify.exe"" --minimized")]));

    [Fact]
    public void Matches_by_item_name() => Assert.True(BootAnalyzer.IsSwitchableInStartup(App with { Path = "" }, [Item("Spotify", "x.exe")]));

    [Fact]
    public void Disabled_or_all_users_items_cannot_be_switched_here()
    {
        Assert.False(BootAnalyzer.IsSwitchableInStartup(App, [Item("Spotify", "Spotify.exe", enabled: false)]));
        Assert.False(BootAnalyzer.IsSwitchableInStartup(App, [Item("Spotify", "Spotify.exe", scope: StartupScope.Machine)]));
    }
}

