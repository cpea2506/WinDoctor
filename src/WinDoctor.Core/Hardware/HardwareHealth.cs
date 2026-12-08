using System.Management;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Hardware;

/// <summary>
/// Describes the health of a physical disk.
/// </summary>
/// <param name="Name">The disk name.</param>
/// <param name="MediaType">The media type, such as SSD or HDD.</param>
/// <param name="BusType">The bus type, such as NVMe or SATA.</param>
/// <param name="SizeBytes">The capacity in bytes.</param>
/// <param name="HealthStatus">The reported health status code.</param>
/// <param name="WearPercent">The wear level as a percentage, if reported.</param>
/// <param name="TemperatureC">The temperature in Celsius, if reported.</param>
/// <param name="PowerOnHours">The hours powered on, if reported.</param>
public sealed record DiskHealthInfo(
    string Name, string MediaType, string BusType, long SizeBytes, ushort HealthStatus,
    int? WearPercent, int? TemperatureC, long? PowerOnHours);

/// <summary>
/// Describes the health of the battery.
/// </summary>
/// <param name="DesignMilliwattHours">The capacity the battery was designed for.</param>
/// <param name="FullChargeMilliwattHours">The capacity the battery holds when full today.</param>
public sealed record BatteryHealthInfo(int DesignMilliwattHours, int FullChargeMilliwattHours)
{
    /// <summary>
    /// Full-charge capacity as a share of the design capacity.
    /// </summary>
    public int HealthPercent => DesignMilliwattHours <= 0 ? 0 : (int)Math.Round(100.0 * FullChargeMilliwattHours / DesignMilliwattHours);
}

/// <summary>
/// Holds the results of a hardware health scan.
/// </summary>
/// <param name="Disks">The disks found.</param>
/// <param name="Battery">The battery health, if a battery is present.</param>
/// <param name="HasBattery">Whether the device has a battery.</param>
/// <param name="Notes">Notes about anything that could not be read.</param>
public sealed record HardwareReport(
    IReadOnlyList<DiskHealthInfo> Disks, BatteryHealthInfo? Battery, bool HasBattery, IReadOnlyList<string> Notes);

/// <summary>
/// Reads disk and battery health from the system.
/// </summary>
public static class HardwareHealth
{
    /// <summary>
    /// Plain-language rating for a battery's remaining capacity.
    /// </summary>
    public static (Severity Level, string Text) RateBattery(int healthPercent) => healthPercent switch
    {
        >= 80 => (Severity.Ok, "Holds most of its original charge."),
        >= 60 => (Severity.Warn, "Worn: it holds noticeably less charge than when new."),
        _ => (Severity.Critical, "Heavily worn. Consider a replacement battery."),
    };

    /// <summary>
    /// Rating for a drive from its Windows health state and, when readable, wear and temperature.
    /// </summary>
    public static (Severity Level, string Text) RateDisk(DiskHealthInfo d)
    {
        if (d.HealthStatus == 2)
        {
            return (Severity.Critical, "Windows reports this drive as unhealthy. Back up now.");
        }

        if (d.HealthStatus == 1)
        {
            return (Severity.Warn, "Windows reports a warning for this drive. Back up your data.");
        }

        if (d.WearPercent is >= 90)
        {
            return (Severity.Critical, $"{d.WearPercent}% of the rated write life is used. Plan a replacement.");
        }

        if (d.WearPercent is >= 70)
        {
            return (Severity.Warn, $"{d.WearPercent}% of the rated write life is used.");
        }

        if (d.TemperatureC is >= 70)
        {
            return (Severity.Warn, $"Running hot at {d.TemperatureC} C.");
        }

        if (d.HealthStatus == 5)
        {
            return (Severity.Skipped, "Windows did not report a health state for this drive.");
        }

        return (Severity.Ok, "Windows reports this drive as healthy.");
    }

    /// <summary>
    /// Formats a number of hours for display.
    /// </summary>
    public static string FormatHours(long hours) =>
        hours >= 24 * 365 ? $"{hours / (24.0 * 365):0.#} years powered on" : hours >= 24 ? $"{hours / 24} days powered on" : $"{hours} hours powered on";

    /// <summary>
    /// Reads physical disks and the battery. Counters that need administrator rights are left empty and explained in the notes.
    /// </summary>
    public static HardwareReport Read()
    {
        var notes = new List<string>();
        var disks = ReadDisks(notes);
        var (battery, has) = ReadBattery(notes);
        return new HardwareReport(disks, battery, has, notes);
    }

    private static List<DiskHealthInfo> ReadDisks(List<string> notes)
    {
        var list = new List<DiskHealthInfo>();
        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            using var searcher = new ManagementObjectSearcher(scope,
                new ObjectQuery("SELECT DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus FROM MSFT_PhysicalDisk"));
            var disks = searcher.Get().Cast<ManagementObject>().ToList();
            var counterDenied = false;
            foreach (var d in disks)
            {
                int? wear = null, temp = null; long? hours = null;
                try
                {
                    // Reliability counters (wear, temperature, power-on hours) are restricted to administrators on most PCs.
                    using var rel = d.GetRelated("MSFT_StorageReliabilityCounter");
                    foreach (ManagementBaseObject c in rel)
                    {
                        wear = c["Wear"] is { } w ? Convert.ToInt32(w) : null;
                        temp = c["Temperature"] is { } t && Convert.ToInt32(t) > 0 ? Convert.ToInt32(t) : null;
                        hours = c["PowerOnHours"] is { } h ? Convert.ToInt64(h) : null;
                    }
                }
                catch
                {
                    counterDenied = true;
                }

                list.Add(new DiskHealthInfo(
                    d["FriendlyName"]?.ToString() ?? "Disk",
                    MediaName(d["MediaType"]), BusName(d["BusType"]),
                    d["Size"] is { } s ? Convert.ToInt64(s) : 0,
                    Convert.ToUInt16(d["HealthStatus"] ?? (ushort)5), wear, temp, hours));
            }
            if (counterDenied)
            {
                notes.Add("Wear, temperature and power-on hours need administrator rights, so only Windows' health state is shown.");
            }

            if (list.Count == 0)
            {
                notes.Add("Windows did not report any physical disks.");
            }
        }
        catch (Exception ex)
        {
            notes.Add($"Disk health could not be read: {ex.Message}");
        }
        return list;
    }

    private static (BatteryHealthInfo?, bool HasBattery) ReadBattery(List<string> notes)
    {
        try
        {
            // Win32_Battery exists only when the PC has a battery; desktops return nothing.
            using var present = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_Battery");
            if (present.Get().Count == 0)
            {
                return (null, false);
            }
        }
        catch (Exception ex)
        {
            notes.Add($"Battery presence could not be read: {ex.Message}");
            return (null, false);
        }

        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            int design = 0, full = 0;
            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DesignedCapacity FROM BatteryStaticData")))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    design = Convert.ToInt32(o["DesignedCapacity"] ?? 0);
                }
            }

            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity")))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    full = Convert.ToInt32(o["FullChargedCapacity"] ?? 0);
                }
            }

            if (design > 0 && full > 0)
            {
                return (new BatteryHealthInfo(design, full), true);
            }

            notes.Add("Windows did not report the battery's design and full-charge capacity.");
        }
        catch (Exception ex)
        {
            notes.Add($"Battery capacity could not be read: {ex.Message}");
        }
        return (null, true);
    }

    private static string MediaName(object? v) => Convert.ToInt32(v ?? 0) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "Drive" };

    private static string BusName(object? v) => Convert.ToInt32(v ?? 0) switch
    {
        17 => "NVMe",
        11 => "SATA",
        8 => "RAID",
        7 => "USB",
        3 => "ATA",
        10 => "SAS",
        _ => "",
    };
}
