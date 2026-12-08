using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Warns when the PC has not been restarted for a long time.
/// </summary>
public sealed class UptimeCheck : IDoctorCheck
{
    /// <summary>
    /// The uptime after which the check warns.
    /// </summary>
    public static readonly TimeSpan WarnAfter = TimeSpan.FromDays(14);

    /// <inheritdoc/>
    public string Id => "uptime";

    /// <inheritdoc/>
    public string Title => "Uptime";

    /// <inheritdoc/>
    public bool IsSlow => false;

    /// <inheritdoc/>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) =>
        Task.FromResult(Evaluate(TimeSpan.FromMilliseconds(Environment.TickCount64)));

    /// <summary>
    /// Rates an uptime value.
    /// </summary>
    public CheckResult Evaluate(TimeSpan uptime)
    {
        var text = Format(uptime);

        return uptime > WarnAfter
            ? new CheckResult(Id, Title, Severity.Warn, $"Up for {text}.", text,
                "Restart (not Shut down: Fast Startup keeps the session alive).")
            : new CheckResult(Id, Title, Severity.Ok, $"Up for {text}.", text);
    }

    /// <summary>
    /// Formats an uptime for display.
    /// </summary>
    public static string Format(TimeSpan t) =>
        t.TotalDays >= 1 ? $"{(int)t.TotalDays} d {t.Hours} h" :
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" :
        $"{Math.Max(0, t.Minutes)} min";
}
