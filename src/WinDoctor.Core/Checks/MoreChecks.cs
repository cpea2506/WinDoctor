using System.Diagnostics.Eventing.Reader;
using System.Management;
using System.ServiceProcess;
using Microsoft.Win32;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Windows Update service state and the last successful install.
/// </summary>
public sealed class WindowsUpdateCheck : IDoctorCheck
{
    /// <summary>
    /// Days without an install after which the check warns.
    /// </summary>
    public const int StaleDays = 60;

    /// <summary>
    /// The stable identifier of this check.
    /// </summary>
    public string Id => "windows-update";

    /// <summary>
    /// The display name of this check.
    /// </summary>
    public string Title => "Windows Update";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            bool disabled;
            using (var sc = new ServiceController("wuauserv"))
            {
                disabled = sc.StartType == ServiceStartMode.Disabled;
            }

            DateTime? last = null;
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\Results\Install"))
            {
                if (k?.GetValue("LastSuccessTime") is string s && DateTime.TryParse(s, out var t))
                {
                    last = DateTime.SpecifyKind(t, DateTimeKind.Utc);
                }
            }
            return Evaluate(disabled, last, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read update state.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Rates the update state from the service setting and the last successful install.
    /// </summary>
    public CheckResult Evaluate(bool serviceDisabled, DateTime? lastSuccessUtc, DateTime nowUtc)
    {
        var detail = $"Last successful install: {(lastSuccessUtc?.ToLocalTime().ToString("g") ?? "unknown")}";
        if (serviceDisabled)
        {
            return new CheckResult(Id, Title, Severity.Warn, "The Windows Update service is disabled.", detail,
                "Set the Windows Update service to Manual in services.msc, or run Maintenance > Reset Windows Update.");
        }

        if (lastSuccessUtc is { } t && (nowUtc - t).TotalDays > StaleDays)
        {
            return new CheckResult(Id, Title, Severity.Warn, $"No update installed for {(int)(nowUtc - t).TotalDays} days.", detail,
                "Open Settings > Windows Update and check for updates.");
        }

        return new CheckResult(Id, Title, Severity.Ok, "Windows Update looks fine.", detail);
    }
}

/// <summary>
/// Devices that report a driver or hardware problem.
/// </summary>
public sealed class DriversCheck : IDoctorCheck
{
    /// <summary>
    /// The stable identifier of this check.
    /// </summary>
    public string Id => "drivers";

    /// <summary>
    /// The display name of this check.
    /// </summary>
    public string Title => "Drivers";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var bad = new List<string>();
            // Code 22 means "disabled by the user", which is not a fault.
            using var s = new ManagementObjectSearcher(
                "SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 AND ConfigManagerErrorCode <> 22");
            foreach (ManagementBaseObject o in s.Get())
            {
                bad.Add($"{o["Name"] ?? "Unknown device"} (code {o["ConfigManagerErrorCode"]})");
            }

            return Evaluate(bad);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read device state.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Rates the list of devices that report driver problems.
    /// </summary>
    public CheckResult Evaluate(IReadOnlyList<string> problems) =>
        problems.Count == 0
            ? new CheckResult(Id, Title, Severity.Ok, "All devices report working drivers.")
            : new CheckResult(Id, Title, Severity.Warn, $"{problems.Count} device(s) have driver problems.",
                string.Join(Environment.NewLine, problems.Take(20)),
                "Open Device Manager, right-click the device and choose Update driver.");
}

/// <summary>
/// App crashes, unexpected shutdowns and blue screens in the last 7 days.
/// </summary>
public sealed class CrashesCheck : IDoctorCheck
{
    /// <summary>
    /// The stable identifier of this check.
    /// </summary>
    public string Id => "crashes";

    /// <summary>
    /// The display name of this check.
    /// </summary>
    public string Title => "Crashes";

    /// <inheritdoc/>
    public bool IsSlow => false;

    private const string Week = "TimeCreated[timediff(@SystemTime) <= 604800000]";

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var apps = Count("Application", $"*[System[Provider[@Name='Application Error'] and (EventID=1000) and {Week}]]");
            var power = Count("System", $"*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=41) and {Week}]]");
            var blue = Count("System", $"*[System[Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] and (EventID=1001) and {Week}]]");
            return Evaluate(apps, power, blue);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read the event log.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Rates the crash counts from the last 7 days.
    /// </summary>
    public CheckResult Evaluate(int appCrashes, int unexpectedShutdowns, int blueScreens)
    {
        var detail = $"App crashes: {appCrashes}{Environment.NewLine}Unexpected shutdowns: {unexpectedShutdowns}{Environment.NewLine}Blue screens: {blueScreens}";
        if (blueScreens > 0)
        {
            return new CheckResult(Id, Title, Severity.Critical, $"Windows crashed with a blue screen {blueScreens} time(s) this week.", detail,
                "Update drivers and Windows, and check Reliability Monitor (perfmon /rel) for the cause.");
        }

        if (unexpectedShutdowns > 0)
        {
            return new CheckResult(Id, Title, Severity.Warn, $"{unexpectedShutdowns} unexpected shutdown(s) this week.", detail,
                "Check power and cooling, and open Reliability Monitor (perfmon /rel).");
        }

        if (appCrashes >= 10)
        {
            return new CheckResult(Id, Title, Severity.Warn, $"Apps crashed {appCrashes} times this week.", detail,
                "Open Reliability Monitor (perfmon /rel) to see which app keeps failing.");
        }

        return new CheckResult(Id, Title, Severity.Ok, appCrashes == 0 ? "No crashes this week." : $"{appCrashes} minor app crash(es) this week.", detail);
    }

    private static int Count(string log, string xpath)
    {
        using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, xpath));
        var n = 0;
        while (reader.ReadEvent() is { } e)
        {
            e.Dispose();
            if (++n >= 1000)
            {
                break;
            }
        }
        return n;
    }
}

/// <summary>
/// Whether Secure Boot is turned on.
/// </summary>
public sealed class SecureBootCheck : IDoctorCheck
{
    /// <summary>
    /// The stable identifier of this check.
    /// </summary>
    public string Id => "secure-boot";

    /// <summary>
    /// The display name of this check.
    /// </summary>
    public string Title => "Secure Boot";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
        return Evaluate(k?.GetValue("UEFISecureBootEnabled") is int v ? v != 0 : null);
    }, ct);

    /// <summary>
    /// Rates the Secure Boot state; null means it could not be read.
    /// </summary>
    public CheckResult Evaluate(bool? enabled) => enabled switch
    {
        true => new CheckResult(Id, Title, Severity.Ok, "Secure Boot is on."),
        false => new CheckResult(Id, Title, Severity.Warn, "Secure Boot is off.", "",
            "Turn it on in your PC's UEFI settings. Windows 11 and many games require it."),
        _ => new CheckResult(Id, Title, Severity.Skipped, "Secure Boot is not supported or could not be read."),
    };
}
