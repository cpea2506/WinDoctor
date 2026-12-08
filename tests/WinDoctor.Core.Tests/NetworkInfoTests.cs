using WinDoctor.Core.Models;
using WinDoctor.Core.Network;
using Xunit;

namespace WinDoctor.Core.Tests;

public class NetworkInfoTests
{
    private const string Netsh = """
        There is 1 interface on the system:

            Name                   : Wi-Fi
            State                  : connected
            SSID                   : Home Net
            BSSID                  : aa:bb:cc:dd:ee:ff
            Radio type             : 802.11ac
            Channel                : 36
            Receive rate (Mbps)    : 866.7
            Transmit rate (Mbps)   : 650
            Signal                 : 91%
        """;

    [Fact]
    public void Parses_a_connected_wifi_interface()
    {
        var w = NetworkInfo.ParseWifi(Netsh)!;
        Assert.Equal("Home Net", w.Ssid);
        Assert.Equal(91, w.SignalPercent);
        Assert.Equal("866.7", w.ReceiveMbps);
        Assert.Equal("36", w.Channel);
    }

    [Fact]
    public void Disconnected_or_foreign_output_gives_null()
    {
        Assert.Null(NetworkInfo.ParseWifi("    State : disconnected\n    SSID : x"));
        Assert.Null(NetworkInfo.ParseWifi("Zustand : verbunden"));
        Assert.Null(NetworkInfo.ParseWifi(""));
    }

    [Theory]
    [InlineData(90, Severity.Ok)]
    [InlineData(50, Severity.Warn)]
    [InlineData(10, Severity.Critical)]
    public void Signal_rating(int pct, Severity expected) => Assert.Equal(expected, NetworkInfo.RateSignal(pct).Level);

    [Fact]
    public void Latency_rating()
    {
        Assert.Equal(Severity.Ok, NetworkInfo.RateLatency(new LatencyResult("h", "h", 4, 4, 12)).Level);
        Assert.Equal(Severity.Warn, NetworkInfo.RateLatency(new LatencyResult("h", "h", 4, 4, 90)).Level);
        Assert.Equal(Severity.Critical, NetworkInfo.RateLatency(new LatencyResult("h", "h", 4, 0, 0)).Level);
        Assert.Equal(25, new LatencyResult("h", "h", 4, 3, 10).LossPercent);
    }
}

