using WinDoctor.Core.Diagnostics;

namespace WinDoctor.Shell;

/// <summary>
/// Runs the health checks on the user's schedule while the app is open or in the notification area (nothing is registered with
/// Task Scheduler) and sends one notification when something needs attention.
/// </summary>
public sealed class ScanScheduler(ISettingsService settings, SystemModel system, INotificationService notifications, TimeProvider clock)
{
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _repeat;

    /// <summary>
    /// Raised when a scan found a problem but no toast or balloon could carry the message, so the window should show it.
    /// </summary>
    public event Action<ScanSummaryResult>? NoticeNeeded;

    /// <summary>
    /// Starts the scheduler on the given dispatcher queue.
    /// </summary>
    public void Start(Microsoft.UI.Dispatching.DispatcherQueue queue)
    {
        var first = queue.CreateTimer();
        first.Interval = TimeSpan.FromSeconds(45); // never compete with startup
        first.IsRepeating = false;
        first.Tick += async (_, _) => await RunIfDueAsync();
        first.Start();

        _repeat = queue.CreateTimer();
        _repeat.Interval = TimeSpan.FromMinutes(15);
        _repeat.Tick += async (_, _) => await RunIfDueAsync();
        _repeat.Start();
    }

    /// <summary>
    /// Runs a scan if one is due under the current schedule.
    /// </summary>
    public async Task RunIfDueAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;

        if (system.IsRunningChecks || !settings.Current.ScheduledScanDue(now))
        {
            return;
        }

        settings.Update(s => s with { LastScheduledScanUtc = now });
        await system.RunChecksAsync();

        var summary = ScanSummary.Build(system.LastResults);

        if (!summary.ShouldNotify)
        {
            return;
        }

        if (!notifications.Notify(summary.Title, summary.Message, summary.Level == WinDoctor.Core.Models.Severity.Critical))
        {
            NoticeNeeded?.Invoke(summary);
        }
    }
}
