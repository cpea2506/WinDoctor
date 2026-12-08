using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Network;

/// <summary>
/// Describes the DNS servers configured on a network adapter.
/// </summary>
/// <param name="Adapter">The adapter name.</param>
/// <param name="Servers">The DNS server addresses.</param>
public sealed record DnsInfo(string Adapter, IReadOnlyList<string> Servers);

/// <summary>
/// Describes the current Wi-Fi connection.
/// </summary>
/// <param name="Ssid">The network name.</param>
/// <param name="SignalPercent">The signal strength as a percentage.</param>
/// <param name="ReceiveMbps">The receive rate in Mbps, if known.</param>
/// <param name="TransmitMbps">The transmit rate in Mbps, if known.</param>
/// <param name="RadioType">The radio type, if known.</param>
/// <param name="Channel">The channel, if known.</param>
public sealed record WifiInfo(string Ssid, int SignalPercent, string? ReceiveMbps, string? TransmitMbps, string? RadioType, string? Channel);

/// <summary>
/// Holds the result of pinging a target.
/// </summary>
/// <param name="Target">The host that was pinged.</param>
/// <param name="Label">A friendly label for the target.</param>
/// <param name="Sent">The number of pings sent.</param>
/// <param name="Received">The number of replies received.</param>
/// <param name="AverageMs">The average round-trip time in milliseconds.</param>
public sealed record LatencyResult(string Target, string Label, int Sent, int Received, double AverageMs)
{
    /// <summary>
    /// Gets the percentage of pings that received no reply.
    /// </summary>
    public int LossPercent => Sent == 0 ? 0 : 100 * (Sent - Received) / Sent;
}

/// <summary>
/// DNS servers, Wi-Fi link quality and a simple latency test. Everything here only reads, except the ping the user asks for.
/// </summary>
public static class NetworkInfo
{
    /// <summary>
    /// Reads the DNS servers configured on each network adapter.
    /// </summary>
    public static IReadOnlyList<DnsInfo> ReadDns()
    {
        var list = new List<DnsInfo>();

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up
                    || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var dns = nic.GetIPProperties().DnsAddresses.Select(a => a.ToString()).Where(s => !s.StartsWith("fec0:", StringComparison.Ordinal)).ToList();

                if (dns.Count > 0)
                {
                    list.Add(new DnsInfo(nic.Name, dns));
                }
            }
        }
        catch
        {
        }

        return list;
    }

    /// <summary>
    /// Parses "netsh wlan show interfaces" output. Returns null when not connected. Works with localized Windows: the SSID key is the same in every language, and the signal is found by its percent value when its label is not English. The rate, radio and channel details are shown only when the labels are English.
    /// </summary>
    public static WifiInfo? ParseWifi(string netsh)
    {
        ArgumentNullException.ThrowIfNull(netsh);

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in netsh.Replace("\r\n", "\n").Split('\n'))
        {
            var i = line.IndexOf(" : ", StringComparison.Ordinal);

            if (i <= 0)
            {
                continue;
            }

            var key = line[..i].Trim();

            if (!map.ContainsKey(key))
            {
                map[key] = line[(i + 3)..].Trim();
            }
        }

        if (map.TryGetValue("State", out var state) && state.StartsWith("disconnect", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!map.TryGetValue("SSID", out var ssid) || ssid.Length == 0)
        {
            return null;
        }

        var percent = map.TryGetValue("Signal", out var sig) ? sig : map.Values.FirstOrDefault(v => v.Length is >= 2 and <= 4 && v.EndsWith('%') && v[..^1].All(char.IsAsciiDigit));
        var signal = percent is not null && int.TryParse(percent.TrimEnd('%'), out var s) ? s : -1;

        if (signal < 0)
        {
            return null;
        }

        return new WifiInfo(ssid, signal, map.GetValueOrDefault("Receive rate (Mbps)"), map.GetValueOrDefault("Transmit rate (Mbps)"),
            map.GetValueOrDefault("Radio type"), map.GetValueOrDefault("Channel"));
    }

    /// <summary>
    /// How long "netsh" may take before the Wi-Fi reading is given up.
    /// </summary>
    public static readonly TimeSpan WifiTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Reads the current Wi-Fi connection, or null if there is none.
    /// </summary>
    public static async Task<WifiInfo?> ReadWifiAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(WifiTimeout);

        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);

            if (p is null)
            {
                return null;
            }

            var text = await p.StandardOutput.ReadToEndAsync(timeout.Token).ConfigureAwait(false);
            await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

            return ParseWifi(text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null; // netsh did not answer in time
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Rates a Wi-Fi signal strength percentage.
    /// </summary>
    public static (Severity Level, string Text) RateSignal(int percent) => percent switch
    {
        >= 70 => (Severity.Ok, "Strong signal."),
        >= 40 => (Severity.Warn, "Fair signal. Moving closer to the router can help."),
        _ => (Severity.Critical, "Weak signal. Expect drops and slow speeds."),
    };

    /// <summary>
    /// Rates a ping result by loss and latency.
    /// </summary>
    public static (Severity Level, string Text) RateLatency(LatencyResult r)
    {
        if (r.Received == 0)
        {
            return (Severity.Critical, "No replies. The target may block pings, or the connection is down.");
        }

        if (r.LossPercent >= 20 || r.AverageMs >= 150)
        {
            return (Severity.Critical, "Slow or unreliable.");
        }

        if (r.LossPercent > 0 || r.AverageMs >= 60)
        {
            return (Severity.Warn, "Noticeable delay or some lost replies.");
        }

        return (Severity.Ok, "Fast and steady.");
    }

    /// <summary>
    /// The first default gateway of an active adapter, for testing the local link.
    /// </summary>
    public static string? DefaultGateway()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().GatewayAddresses)
                .Select(g => g.Address.ToString())
                .FirstOrDefault(a => a != "0.0.0.0" && a != "::");
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Pings a host and returns the latency and loss.
    /// </summary>
    public static async Task<LatencyResult> PingAsync(string host, string label, int count = 4, CancellationToken ct = default)
    {
        var ok = 0; long total = 0;
        using var ping = new Ping();

        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var reply = await ping.SendPingAsync(host, 1500).ConfigureAwait(false);

                if (reply.Status == IPStatus.Success)
                {
                    ok++;
                    total += reply.RoundtripTime;
                }
            }
            catch (PingException)
            {
            }
        }

        return new LatencyResult(host, label, count, ok, ok == 0 ? 0 : (double)total / ok);
    }
}
