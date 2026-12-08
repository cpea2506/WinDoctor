using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;

namespace WinDoctor.Services;

/// <summary>
/// Tells the user about lasting problems (memory nearly full, one app hogging the processor) when they opted in and the tray is available.
/// </summary>
public sealed class NudgeService
{
    private readonly ISettingsService _settings;
    private readonly TrayController _tray;
    private readonly INotificationService _notifications;
    private readonly NudgeTracker _nudges = new();

    /// <summary>
    /// Creates the service that nudges the user about problems found by scans.
    /// </summary>
    public NudgeService(ISettingsService settings, SystemModel system, TrayController tray, INotificationService notifications)
    {
        _settings = settings;
        _tray = tray;
        _notifications = notifications;
        system.SnapshotTaken += OnSnapshot;
    }

    private void OnSnapshot(HealthSnapshot snap, Severity verdict)
    {
        if (!_tray.IsActive || !_settings.Current.Nudges)
        {
            return;
        }

        foreach (var n in _nudges.Observe(snap, DateTime.UtcNow))
        {
            _notifications.Notify(n.Title, n.Message);
        }
    }
}
