using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

public sealed class UptimeCheck : IDoctorCheck
{
    public static readonly TimeSpan WarnAfter = TimeSpan.FromDays(14);

    public string Id => "uptime";
    public string Title => "Uptime";
    public bool IsSlow => false;

    public Task<CheckResult> RunAsync(CancellationToken ct = default) =>
        Task.FromResult(Evaluate(TimeSpan.FromMilliseconds(Environment.TickCount64)));

    public CheckResult Evaluate(TimeSpan uptime)
    {
        string text = Format(uptime);
        return uptime > WarnAfter
            ? new CheckResult(Id, Title, Severity.Warn, $"Up for {text}.", text,
                "Restart (not Shut down: Fast Startup keeps the session alive).")
            : new CheckResult(Id, Title, Severity.Ok, $"Up for {text}.", text);
    }

    public static string Format(TimeSpan t) =>
        t.TotalDays >= 1 ? $"{(int)t.TotalDays} d {t.Hours} h" :
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" :
        $"{Math.Max(0, t.Minutes)} min";
}
