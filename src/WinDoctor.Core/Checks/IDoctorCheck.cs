using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

public interface IDoctorCheck
{
    string Id { get; }
    string Title { get; }

    /// <summary>
    /// Slow checks (minutes) are run only on demand.
    /// </summary>
    bool IsSlow { get; }

    /// <summary>
    /// Must never throw: failures are reported as <see cref="Severity.Skipped"/>.
    /// </summary>
    Task<CheckResult> RunAsync(CancellationToken ct = default);
}

public static class DoctorChecks
{
    public static IReadOnlyList<IDoctorCheck> All { get; } =
    [
        new DiskHealthCheck(),
        new PendingRebootCheck(),
        new SearchServiceCheck(),
        new UptimeCheck(),
        new SecurityCheck(),
        new SecureBootCheck(),
        new WindowsUpdateCheck(),
        new DriversCheck(),
        new CrashesCheck(),
        new DefenderDefinitionsCheck(),
        new BatteryCheck(),
        new ServicesCheck(),
        new NetworkConfigCheck(),
        new StorageCheck(),
        new WslDisksCheck(),
    ];
}
