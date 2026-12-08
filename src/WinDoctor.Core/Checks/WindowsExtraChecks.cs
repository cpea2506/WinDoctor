using System.Management;
using Microsoft.Win32;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Battery wear: full-charge capacity compared with the design capacity.
/// </summary>
public sealed class BatteryCheck : IDoctorCheck
{
    /// <summary>
    /// Wear percentage at or above which the battery check warns.
    /// </summary>
    public const double WarnWearPercent = 40;

    /// <inheritdoc/>
    public string Id => "battery";

    /// <inheritdoc/>
    public string Title => "Battery";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var design = Read("BatteryStaticData", "DesignedCapacity");
            var full = Read("BatteryFullChargedCapacity", "FullChargedCapacity");
            return Evaluate(design, full);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "No battery information available.", ex.Message);
        }
    }, ct);

    private static long Read(string cls, string prop)
    {
        using var s = new ManagementObjectSearcher(@"root\WMI", $"SELECT {prop} FROM {cls}");
        foreach (ManagementBaseObject o in s.Get())
        {
            return Convert.ToInt64(o[prop] ?? 0);
        }

        return 0;
    }

    /// <summary>
    /// Judges battery health from the design and full-charge capacities in milliwatt-hours.
    /// </summary>
    public CheckResult Evaluate(long designMwh, long fullMwh)
    {
        if (designMwh <= 0 || fullMwh <= 0)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "No battery found (or it does not report capacity).");
        }

        var wear = Math.Clamp(100.0 * (1 - (double)fullMwh / designMwh), 0, 100);
        var detail = $"Design capacity: {designMwh / 1000.0:0.#} Wh{Environment.NewLine}Full charge now: {fullMwh / 1000.0:0.#} Wh";
        return wear >= WarnWearPercent
            ? new CheckResult(Id, Title, Severity.Warn, $"Battery holds {100 - wear:0}% of its original charge.", detail,
                "Run powercfg /batteryreport for details. Consider a replacement if runtime is too short.")
            : new CheckResult(Id, Title, Severity.Ok, $"Battery holds {100 - wear:0}% of its original charge.", detail);
    }
}

/// <summary>
/// Automatic services that stopped with an error.
/// </summary>
public sealed class ServicesCheck : IDoctorCheck
{
    /// <inheritdoc/>
    public string Id => "services";

    /// <inheritdoc/>
    public string Title => "Services";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var failed = new List<string>();
            // 1077 means "never started since boot", which is normal for trigger-start services.
            using var s = new ManagementObjectSearcher(
                "SELECT Name, DisplayName, ExitCode FROM Win32_Service WHERE StartMode='Auto' AND State='Stopped' AND ExitCode<>0 AND ExitCode<>1077");
            foreach (ManagementBaseObject o in s.Get())
            {
                failed.Add($"{o["DisplayName"] ?? o["Name"]} (error {o["ExitCode"]})");
            }

            return Evaluate(failed);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read services.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Judges the check from the names of automatic services that stopped with an error.
    /// </summary>
    public CheckResult Evaluate(IReadOnlyList<string> failed) =>
        failed.Count == 0
            ? new CheckResult(Id, Title, Severity.Ok, "No automatic service has failed.")
            : new CheckResult(Id, Title, Severity.Warn, $"{failed.Count} automatic service(s) stopped with an error.",
                string.Join(Environment.NewLine, failed.Take(20)),
                "Open services.msc, find the service and try Start. If it fails again, check Event Viewer.");
}

/// <summary>
/// Proxy setting and hosts-file redirects: two classic causes of "no internet" on one site or app.
/// </summary>
public sealed class NetworkConfigCheck : IDoctorCheck
{
    /// <inheritdoc/>
    public string Id => "network-config";

    /// <inheritdoc/>
    public string Title => "Proxy and hosts file";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            string? proxy = null;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
            {
                if (k?.GetValue("ProxyEnable") is int e && e != 0)
                {
                    proxy = k.GetValue("ProxyServer") as string ?? "(automatic)";
                }
            }
            var hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");
            var redirects = File.Exists(hostsPath) ? Redirects(ParseHosts(File.ReadAllText(hostsPath))) : [];
            return Evaluate(proxy, redirects);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read network settings.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Non-comment lines as (address, host names).
    /// </summary>
    public static IReadOnlyList<(string Ip, string[] Hosts)> ParseHosts(string text)
    {
        var list = new List<(string, string[])>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw;
            var hash = line.IndexOf('#');
            if (hash >= 0)
            {
                line = line[..hash];
            }

            var parts = line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                list.Add((parts[0], parts[1..]));
            }
        }
        return list;
    }

    /// <summary>
    /// Entries pointing at a real address. Mapping to 0.0.0.0 or loopback only blocks a name, which ad blockers do on purpose.
    /// </summary>
    public static IReadOnlyList<string> Redirects(IReadOnlyList<(string Ip, string[] Hosts)> entries) =>
        entries.Where(e => !(e.Ip == "0.0.0.0" || e.Ip == "::" || e.Ip == "::1" || e.Ip.StartsWith("127.")))
               .Select(e => $"{e.Ip}  {string.Join(' ', e.Hosts)}").ToList();

    /// <summary>
    /// Judges the check from the proxy server in use, if any, and the redirecting hosts entries.
    /// </summary>
    public CheckResult Evaluate(string? proxyServer, IReadOnlyList<string> redirects)
    {
        var problems = new List<string>();
        if (proxyServer is not null)
        {
            problems.Add($"A proxy is set ({proxyServer})");
        }

        if (redirects.Count > 0)
        {
            problems.Add($"{redirects.Count} hosts entr{(redirects.Count == 1 ? "y sends" : "ies send")} a name to another address");
        }

        if (problems.Count == 0)
        {
            return new CheckResult(Id, Title, Severity.Ok, "No proxy, and no redirecting hosts entries.");
        }

        return new CheckResult(Id, Title, Severity.Warn, string.Join("; ", problems) + ".",
            string.Join(Environment.NewLine, redirects.Take(20)),
            "If you did not set these up, check Settings > Network > Proxy, and remove stale lines from C:\\Windows\\System32\\drivers\\etc\\hosts.");
    }
}

/// <summary>
/// Big system files, so you know where space went (hibernation, pagefile, old Windows copy).
/// </summary>
public sealed class StorageCheck : IDoctorCheck
{
    /// <summary>
    /// Size of the old Windows copy at or above which the storage check warns.
    /// </summary>
    public const long WindowsOldWarnBytes = 1L << 30;

    /// <inheritdoc/>
    public string Id => "storage";

    /// <inheritdoc/>
    public string Title => "System storage";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? @"C:\";
            long Len(string name) { try { var f = new FileInfo(Path.Combine(root, name)); return f.Exists ? f.Length : 0; } catch { return 0; } }
            var old = Path.Combine(root, "Windows.old");
            var oldSize = Directory.Exists(old) ? FileSize.Of(old) : 0;
            return Evaluate(Len("hiberfil.sys"), Len("pagefile.sys") + Len("swapfile.sys"), oldSize);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read system files.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Judges the check from the sizes of the hibernation file, page files and old Windows copy.
    /// </summary>
    public CheckResult Evaluate(long hiberfil, long pagefile, long windowsOld)
    {
        var detail = string.Join(Environment.NewLine,
            $"Hibernation file: {FileSize.Format(hiberfil)}",
            $"Page file: {FileSize.Format(pagefile)}",
            $"Previous Windows (Windows.old): {FileSize.Format(windowsOld)}");
        if (windowsOld >= WindowsOldWarnBytes)
        {
            return new CheckResult(Id, Title, Severity.Warn, $"An old Windows copy uses {FileSize.Format(windowsOld)}.", detail,
                "Open Settings > System > Storage > Temporary files and tick \"Previous Windows installation(s)\". You cannot go back to the old version afterwards.");
        }

        return new CheckResult(Id, Title, Severity.Ok, $"Hibernation and page file use {FileSize.Format(hiberfil + pagefile)}.", detail);
    }
}

/// <summary>
/// WSL and Docker disks only grow. Reports their size so you can compact them.
/// </summary>
public sealed class WslDisksCheck : IDoctorCheck
{
    /// <summary>
    /// Total virtual disk size at or above which the check warns.
    /// </summary>
    public const long WarnBytes = 20L << 30;

    /// <inheritdoc/>
    public string Id => "wsl-disks";

    /// <inheritdoc/>
    public string Title => "WSL and Docker disks";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var found = new List<(string Path, long Bytes)>();
            foreach (var dir in new[] { Path.Combine(local, "Packages"), Path.Combine(local, "Docker"), Path.Combine(local, "wsl") })
            {
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*.vhdx", FileSize.Recursive))
                {
                    try
                    {
                        found.Add((f.FullName, f.Length));
                    }
                    catch
                    {
                    }
                }
            }
            return Evaluate(found);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not look for virtual disks.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Judges the check from the WSL and Docker virtual disks that were found.
    /// </summary>
    public CheckResult Evaluate(IReadOnlyList<(string Path, long Bytes)> disks)
    {
        if (disks.Count == 0)
        {
            return new CheckResult(Id, Title, Severity.Ok, "No WSL or Docker disks found.");
        }

        var total = disks.Sum(d => d.Bytes);
        var detail = string.Join(Environment.NewLine, disks.OrderByDescending(d => d.Bytes).Select(d => $"{FileSize.Format(d.Bytes)}  {d.Path}"));
        return total >= WarnBytes
            ? new CheckResult(Id, Title, Severity.Warn, $"Virtual disks use {FileSize.Format(total)}.", detail,
                "Run wsl --shutdown, then compact: wsl --manage <distro> --set-sparse true, or Optimize-VHD -Mode Full (admin).")
            : new CheckResult(Id, Title, Severity.Ok, $"Virtual disks use {FileSize.Format(total)}.", detail);
    }
}

/// <summary>
/// Age of Microsoft Defender's virus definitions.
/// </summary>
public sealed class DefenderDefinitionsCheck : IDoctorCheck
{
    /// <summary>
    /// Definition age in days above which the check warns.
    /// </summary>
    public const int WarnDays = 7;

    /// <inheritdoc/>
    public string Id => "defender-definitions";

    /// <inheritdoc/>
    public string Title => "Defender definitions";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            using var s = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\Microsoft\Windows\Defender"),
                new ObjectQuery("SELECT AntivirusSignatureAge FROM MSFT_MpComputerStatus"));
            foreach (ManagementBaseObject o in s.Get())
            {
                return Evaluate(Convert.ToInt32(o["AntivirusSignatureAge"]));
            }

            return Evaluate(null);
        }
        catch
        {
            return Evaluate(null);
        }
    }, ct);

    /// <summary>
    /// Judges the check from the age of the virus definitions in days, or null when unknown.
    /// </summary>
    public CheckResult Evaluate(int? ageDays) => ageDays switch
    {
        null => new CheckResult(Id, Title, Severity.Skipped, "Defender is not the active antivirus, or could not be read."),
        > WarnDays => new CheckResult(Id, Title, Severity.Warn, $"Virus definitions are {ageDays} days old.", "",
            "Open Windows Security > Virus & threat protection > Protection updates and press Check for updates."),
        _ => new CheckResult(Id, Title, Severity.Ok, ageDays == 0 ? "Virus definitions are up to date." : $"Virus definitions are {ageDays} day(s) old."),
    };
}
