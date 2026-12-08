using System.Management;
using Microsoft.Win32;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Defender real-time protection, Firewall profiles and UAC (replaces the macOS SIP check).
/// </summary>
public sealed class SecurityCheck : IDoctorCheck
{
    /// <summary>
    /// The stable identifier of this check.
    /// </summary>
    public string Id => "security";

    /// <summary>
    /// The display name of this check.
    /// </summary>
    public string Title => "Security";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            return Evaluate(ReadDefender(), ReadFirewall(), ReadUac());
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read security state.", ex.Message);
        }
    }, ct);

    /// <param name="defenderRealtime">null when Defender is not the active AV or cannot be read.</param>
    /// <param name="firewallAllOn">null when the firewall state cannot be read.</param>
    /// <param name="uacOn">null when the UAC state cannot be read.</param>
    public CheckResult Evaluate(bool? defenderRealtime, bool? firewallAllOn, bool? uacOn)
    {
        var detail = string.Join(Environment.NewLine,
            $"Defender real-time protection: {Fmt(defenderRealtime)}",
            $"Firewall (all profiles): {Fmt(firewallAllOn)}",
            $"User Account Control: {Fmt(uacOn)}");

        var problems = new List<string>();
        if (firewallAllOn == false)
        {
            problems.Add("Firewall is off");
        }

        if (uacOn == false)
        {
            problems.Add("UAC is off");
        }

        if (problems.Count > 0)
        {
            return new CheckResult(Id, Title, Severity.Critical, string.Join("; ", problems) + ".", detail,
                "Turn it on in Windows Security and User Account Control settings.");
        }

        if (defenderRealtime == false)
        {
            return new CheckResult(Id, Title, Severity.Warn, "Defender real-time protection is off.", detail,
                "Turn it on in Windows Security, unless another antivirus is active.");
        }

        return new CheckResult(Id, Title, Severity.Ok, "Core protections are on.", detail);
    }

    private static string Fmt(bool? v) => v switch { true => "On", false => "Off", _ => "Unknown" };

    private static bool? ReadDefender()
    {
        try
        {
            using var s = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\Microsoft\Windows\Defender"),
                new ObjectQuery("SELECT RealTimeProtectionEnabled FROM MSFT_MpComputerStatus"));
            foreach (ManagementBaseObject o in s.Get())
            {
                return Convert.ToBoolean(o["RealTimeProtectionEnabled"]);
            }
        }
        catch
        {
            /* Defender WMI provider absent */
        }
        return null;
    }

    private static bool? ReadFirewall()
    {
        var root = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\";
        var any = false;
        foreach (var profile in new[] { "DomainProfile", "StandardProfile", "PublicProfile" })
        {
            using var k = Registry.LocalMachine.OpenSubKey(root + profile);
            if (k?.GetValue("EnableFirewall") is int v)
            {
                any = true;
                if (v == 0)
                {
                    return false;
                }
            }
        }
        return any ? true : null;
    }

    private static bool? ReadUac()
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System");
        return k?.GetValue("EnableLUA") is int v ? v != 0 : null;
    }
}
