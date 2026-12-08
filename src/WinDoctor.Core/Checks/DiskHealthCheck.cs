using System.Management;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Physical disk health (the Windows counterpart of the SMART status check).
/// </summary>
public sealed class DiskHealthCheck : IDoctorCheck
{
    /// <summary>
    /// The check's identifier.
    /// </summary>
    public string Id => "disk-health";

    /// <summary>
    /// The check's display name.
    /// </summary>
    public string Title => "Disk health";

    /// <summary>
    /// Whether the check takes long to run.
    /// </summary>
    public bool IsSlow => false;

    /// <summary>
    /// Runs the check.
    /// </summary>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            var disks = new List<(string Name, ushort Health)>();
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            using var searcher = new ManagementObjectSearcher(
                scope, new ObjectQuery("SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk"));
            foreach (ManagementBaseObject d in searcher.Get())
            {
                disks.Add((d["FriendlyName"]?.ToString() ?? "Disk", Convert.ToUInt16(d["HealthStatus"] ?? (ushort)5)));
            }
            return Evaluate(disks);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Could not read disk health.", ex.Message);
        }
    }, ct);

    /// <param name="disks">HealthStatus: 0 Healthy, 1 Warning, 2 Unhealthy, 5 Unknown.</param>
    public CheckResult Evaluate(IReadOnlyList<(string Name, ushort Health)> disks)
    {
        if (disks.Count == 0)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "No physical disks reported.");
        }

        var detail = string.Join(Environment.NewLine, disks.Select(d => $"{d.Name}: {Label(d.Health)}"));
        var bad = disks.Where(d => d.Health == 2).ToList();
        var warn = disks.Where(d => d.Health == 1).ToList();

        if (bad.Count > 0)
        {
            return new CheckResult(Id, Title, Severity.Critical,
                $"{bad[0].Name} reports Unhealthy. Back up now.", detail,
                "Back up your data immediately, then replace the drive.");
        }

        if (warn.Count > 0)
        {
            return new CheckResult(Id, Title, Severity.Warn,
                $"{warn[0].Name} reports a warning.", detail,
                "Back up your data and check the drive vendor's tool.");
        }

        if (disks.All(d => d.Health == 5))
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Disk health status is unknown.", detail);
        }

        return new CheckResult(Id, Title, Severity.Ok,
            disks.Count == 1 ? "Disk is healthy." : $"All {disks.Count} disks are healthy.", detail);
    }

    private static string Label(ushort h) => h switch
    {
        0 => "Healthy",
        1 => "Warning",
        2 => "Unhealthy",
        _ => "Unknown",
    };
}
