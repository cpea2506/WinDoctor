namespace WinDoctor.Core.Diagnostics;

/// <summary>
/// How sure the analyzer is about a cause.
/// </summary>
public enum Confidence
{
    /// <summary>
    /// A possible cause, not strongly indicated.
    /// </summary>
    Low = 0,

    /// <summary>
    /// A likely cause.
    /// </summary>
    Medium = 1,

    /// <summary>
    /// A very likely cause.
    /// </summary>
    High = 2,
}

/// <summary>
/// How full memory is.
/// </summary>
public enum MemoryPressure
{
    /// <summary>
    /// Memory use is comfortable.
    /// </summary>
    Normal,

    /// <summary>
    /// Memory is getting full.
    /// </summary>
    Warning,

    /// <summary>
    /// Memory is almost full.
    /// </summary>
    Critical,
}

/// <summary>
/// A process and its resource use at one sample.
/// </summary>
/// <param name="Name">The process name.</param>
/// <param name="Pid">The process id.</param>
/// <param name="CpuPercent">CPU use as a percentage.</param>
/// <param name="WorkingSetBytes">Working-set memory in bytes.</param>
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
    /// <summary>
    /// How full memory is, derived from the used percentage.
    /// </summary>
    public MemoryPressure Pressure => MemoryUsedPercent switch
    {
        >= 95 => MemoryPressure.Critical,
        >= 85 => MemoryPressure.Warning,
        _ => MemoryPressure.Normal,
    };
}

/// <summary>
/// One likely reason the PC feels slow.
/// </summary>
/// <param name="Title">The short name of the cause.</param>
/// <param name="Detail">The explanation shown to the user.</param>
/// <param name="Confidence">How sure the analyzer is about this cause.</param>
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

    /// <summary>
    /// Ranks the likely causes of slowness for a snapshot, most likely first.
    /// </summary>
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
