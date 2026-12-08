namespace WinDoctor.Core.Diagnostics;

public enum Confidence { Low = 0, Medium = 1, High = 2 }

public enum MemoryPressure { Normal, Warning, Critical }

public sealed record ProcessSample(string Name, int Pid, double CpuPercent, long WorkingSetBytes);

/// <summary>
/// One point-in-time reading of the machine.
/// </summary>
public sealed record HealthSnapshot(
    double CpuPercent,
    double MemoryUsedPercent,
    long MemoryUsedBytes,
    long MemoryTotalBytes,
    double SystemDriveFreePercent,
    bool BatterySaver,
    TimeSpan Uptime,
    IReadOnlyList<ProcessSample> TopProcesses)
{
    public MemoryPressure Pressure => MemoryUsedPercent switch
    {
        >= 95 => MemoryPressure.Critical,
        >= 85 => MemoryPressure.Warning,
        _ => MemoryPressure.Normal,
    };
}

public sealed record SlownessCause(string Title, string Detail, Confidence Confidence);

/// <summary>
/// Turns a snapshot into a ranked list of "why is it slow" causes. Pure, no I/O.
/// </summary>
public static class SlownessAnalyzer
{
    /// <summary>
    /// Normal background jobs: only low confidence even when busy.
    /// </summary>
    public static readonly HashSet<string> BackgroundJobs = new(StringComparer.OrdinalIgnoreCase)
    {
        "MsMpEng", "TiWorker", "TrustedInstaller", "SearchIndexer", "SearchProtocolHost",
        "MoUsoCoreWorker", "CompatTelRunner", "svchost", "wuauclt",
    };

    /// <summary>
    /// System processes that must never be blamed for user-facing slowness.
    /// </summary>
    public static readonly HashSet<string> SystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "System Idle Process", "Registry", "Memory Compression", "dwm", "csrss",
    };

    public static IReadOnlyList<SlownessCause> Analyze(HealthSnapshot s)
    {
        var causes = new List<SlownessCause>();

        if (s.SystemDriveFreePercent < 15)
        {
            causes.Add(new("Disk almost full",
                $"Only {s.SystemDriveFreePercent:0}% of the system drive is free. Windows needs room for the pagefile and updates.",
                s.SystemDriveFreePercent < 10 ? Confidence.High : Confidence.Medium));
        }

        if (s.Pressure != MemoryPressure.Normal)
        {
            causes.Add(new("Memory pressure",
                $"{s.MemoryUsedPercent:0}% of RAM is in use, so Windows is compressing and paging.",
                s.Pressure == MemoryPressure.Critical ? Confidence.High : Confidence.Medium));
        }

        if (s.BatterySaver)
        {
            causes.Add(new("Battery Saver is on", "Windows is limiting background work and CPU speed.", Confidence.Medium));
        }

        foreach (var p in s.TopProcesses.OrderByDescending(p => p.CpuPercent))
        {
            if (p.CpuPercent < 30 || SystemProcesses.Contains(p.Name))
            {
                continue;
            }

            var background = BackgroundJobs.Contains(p.Name);

            if (background)
            {
                causes.Add(new($"{p.Name} is busy",
                    $"Using {p.CpuPercent:0}% CPU. This is normally temporary background work.", Confidence.Low));
            }
            else if (p.CpuPercent >= 80)
            {
                causes.Add(new($"{p.Name} is using a lot of CPU",
                    $"Using {p.CpuPercent:0}% CPU.", Confidence.Medium));
            }
        }

        if (s.Uptime > TimeSpan.FromDays(14))
        {
            causes.Add(new("Not restarted in a while",
                $"Up for {(int)s.Uptime.TotalDays} days. A restart clears leaks and finishes updates.", Confidence.Low));
        }

        return causes.OrderByDescending(c => c.Confidence).ToList();
    }

    /// <summary>
    /// Overall verdict for the Overview page and the tray icon.
    /// </summary>
    public static Models.Severity Verdict(HealthSnapshot s, IReadOnlyList<SlownessCause> causes)
    {
        if (s.Pressure == MemoryPressure.Critical || s.SystemDriveFreePercent < 5)
        {
            return Models.Severity.Critical;
        }

        return causes.Any(c => c.Confidence >= Confidence.Medium) ? Models.Severity.Warn : Models.Severity.Ok;
    }
}
