namespace WinDoctor.Core.Diagnostics;

/// <summary>
/// A notification worth showing to the user.
/// </summary>
/// <param name="Key">Identifies the problem, so the same one is not repeated.</param>
/// <param name="Title">The notification title.</param>
/// <param name="Message">The notification text.</param>
public sealed record Nudge(string Key, string Title, string Message);

/// <summary>
/// Decides when a notification is worth showing: a problem must last 120 s, and the same one is not repeated
/// for 30 minutes. Pure: pass the time in.
/// </summary>
public sealed class NudgeTracker
{
    /// <summary>
    /// How long a problem must last before it is reported.
    /// </summary>
    public static readonly TimeSpan Sustain = TimeSpan.FromSeconds(120);

    /// <summary>
    /// How long before the same problem is reported again.
    /// </summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(30);

    /// <summary>
    /// CPU use in percent that counts as a problem.
    /// </summary>
    public const double CpuThreshold = 90;

    private readonly Dictionary<string, DateTime> _since = new();
    private readonly Dictionary<string, DateTime> _lastFired = new();

    /// <summary>
    /// Takes a reading and returns any notifications that should be shown now.
    /// </summary>
    public IReadOnlyList<Nudge> Observe(HealthSnapshot s, DateTime now)
    {
        var active = new Dictionary<string, (string Title, string Message)>();

        if (s.Pressure == MemoryPressure.Critical)
        {
            active["memory"] = ("Memory is almost full",
                $"{s.MemoryUsedPercent:0}% of RAM has been in use for a while. Close apps you do not need.");
        }

        foreach (var p in s.TopProcesses)
        {
            if (p.CpuPercent < CpuThreshold || SlownessAnalyzer.SystemProcesses.Contains(p.Name))
            {
                continue;
            }

            active[$"cpu:{p.Name}"] = ($"{p.Name} is using a lot of CPU",
                $"It has been using about {p.CpuPercent:0}% CPU. Your PC may feel slow.");
        }

        foreach (var key in _since.Keys.Where(k => !active.ContainsKey(k)).ToList())
        {
            _since.Remove(key); // the problem went away: restart the clock
        }

        var fire = new List<Nudge>();

        foreach (var (key, (title, message)) in active)
        {
            if (!_since.TryGetValue(key, out var first))
            {
                _since[key] = now;
                continue;
            }

            if (now - first < Sustain)
            {
                continue;
            }

            if (_lastFired.TryGetValue(key, out var last) && now - last < Cooldown)
            {
                continue;
            }

            _lastFired[key] = now;
            fire.Add(new Nudge(key, title, message));
        }

        return fire;
    }
}
