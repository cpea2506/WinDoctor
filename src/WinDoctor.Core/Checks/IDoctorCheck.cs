using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// A single health check.
/// </summary>
public interface IDoctorCheck
{
    /// <summary>
    /// A stable identifier for the check.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// The name shown to the user.
    /// </summary>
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

/// <summary>
/// The set of health checks WinDoctor runs.
/// </summary>
public static class DoctorChecks
{
    /// <summary>
    /// Every health check, in display order.
    /// </summary>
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
