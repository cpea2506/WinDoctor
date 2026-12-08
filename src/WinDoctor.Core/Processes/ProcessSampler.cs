using System.Diagnostics;

namespace WinDoctor.Core.Processes;

/// <summary>
/// One running process, as listed.
/// </summary>
public sealed record ProcessInfo(
    int Id, string Name, double CpuPercent, long WorkingSetBytes, int Handles, int Threads, string? Path);

/// <summary>
/// Lists running processes. Keep one instance: CPU % is the change in processor time between two calls,
/// so the first call reports 0 for everything.
/// </summary>
public sealed class ProcessSampler
{
    private readonly Dictionary<int, (DateTime StartUtc, TimeSpan Cpu)> _last = new();
    private readonly Dictionary<int, (DateTime StartUtc, string? Path)> _paths = new();
    private DateTime _lastSampleUtc = DateTime.MinValue;

    /// <summary>
    /// Lists the running processes with CPU use since the previous call.
    /// </summary>
    public IReadOnlyList<ProcessInfo> Sample()
    {
        var now = DateTime.UtcNow;
        var elapsed = _lastSampleUtc == DateTime.MinValue ? 0 : (now - _lastSampleUtc).TotalSeconds;
        var current = new Dictionary<int, (DateTime, TimeSpan)>();
        var result = new List<ProcessInfo>();

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    DateTime start = SafeStart(p);
                    double cpu = 0;

                    if (TryCpu(p, out var cpuTime))
                    {
                        current[p.Id] = (start, cpuTime);
                        // Same pid with a different start time is a recycled id, not the same process.
                        if (elapsed > 0 && _last.TryGetValue(p.Id, out var prev) && prev.StartUtc == start)
                        {
                            cpu = Math.Clamp((cpuTime - prev.Cpu).TotalSeconds / (elapsed * Environment.ProcessorCount) * 100.0, 0, 100);
                        }
                    }

                    result.Add(new ProcessInfo(p.Id, p.ProcessName, cpu, p.WorkingSet64, p.HandleCount, p.Threads.Count, PathOf(p, start)));
                }
                catch
                {
                    /* exited while we were reading it */
                }
            }
        }

        _last.Clear();

        foreach (var kv in current)
        {
            _last[kv.Key] = kv.Value;
        }

        var live = result.Select(r => r.Id).ToHashSet();

        foreach (var gone in _paths.Keys.Where(k => !live.Contains(k)).ToList())
        {
            _paths.Remove(gone);
        }

        _lastSampleUtc = now;

        return result;
    }

    private static DateTime SafeStart(Process p)
    {
        try
        {
            return p.StartTime.ToUniversalTime();
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    private static bool TryCpu(Process p, out TimeSpan cpu)
    {
        try
        {
            cpu = p.TotalProcessorTime;

            return true;
        }
        // access denied for protected system processes
        catch
        {
            cpu = default;

            return false;
        }
    }

    private string? PathOf(Process p, DateTime start)
    {
        if (_paths.TryGetValue(p.Id, out var cached) && cached.StartUtc == start)
        {
            return cached.Path;
        }

        string? path = null;

        try
        {
            path = p.MainModule?.FileName;
        }
        catch
        {
        }

        _paths[p.Id] = (start, path);

        return path;
    }
}
