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

public class BootAnalyzerTests
{
    private const string Fixture = """
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>100</EventID><TimeCreated SystemTime="2026-12-07T08:00:00.000000000Z" /></System>
          <EventData><Data Name="BootTime">48210</Data><Data Name="MainPathBootTime">31000</Data><Data Name="BootPostBootTime">17210</Data><Data Name="BootIsDegradation">true</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>101</EventID><TimeCreated SystemTime="2026-12-07T08:01:00.000000000Z" /></System>
          <EventData><Data Name="Name">Spotify.exe</Data><Data Name="FriendlyName">Spotify</Data><Data Name="Path">C:\Spotify\Spotify.exe</Data><Data Name="TotalTime">9000</Data><Data Name="DegradationTime">6500</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>101</EventID><TimeCreated SystemTime="2026-12-01T08:01:00.000000000Z" /></System>
          <EventData><Data Name="Name">Spotify.exe</Data><Data Name="FriendlyName">Spotify</Data><Data Name="TotalTime">4000</Data><Data Name="DegradationTime">2000</Data></EventData>
        </Event>
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>999</EventID><TimeCreated SystemTime="2026-12-01T08:01:00.000000000Z" /></System>
        </Event>
        """;

    [Fact]
    public void Parses_boots_and_apps_and_skips_unknown_events()
    {
        var r = BootAnalyzer.Parse(Fixture);
        var boot = Assert.Single(r.Boots);
        Assert.Equal(48210, boot.BootMs);
        Assert.Equal(31000, boot.MainPathMs);
        Assert.True(boot.IsDegradation);
        Assert.Equal(2, r.Apps.Count);
    }

    [Fact]
    public void Top_apps_keep_the_worst_measurement_per_app()
    {
        var top = BootAnalyzer.TopApps(BootAnalyzer.Parse(Fixture));
        var spotify = Assert.Single(top);
        Assert.Equal(6500, spotify.DegradationMs);
    }

    [Fact]
    public void Garbage_input_gives_an_empty_report()
    {
        var r = BootAnalyzer.Parse("<<not xml");
        Assert.Empty(r.Boots);
        Assert.Empty(r.Apps);
    }

    [Theory]
    [InlineData(500, "500 ms")]
    [InlineData(6500, "6.5 s")]
    public void Seconds_formats(long ms, string expected) => Assert.Equal(expected, BootAnalyzer.Seconds(ms));
}

