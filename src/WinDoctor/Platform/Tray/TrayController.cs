using WinDoctor.Core.Models;

namespace WinDoctor.Platform.Tray;

/// <summary>
/// Owns the tray icon: shows the health verdict and follows the settings toggle. Notifications are sent by <see cref="INotificationService"/>.
/// </summary>
public sealed class TrayController : IDisposable
{
    private readonly ISettingsService _settings;
    private readonly SystemModel _system;
    private readonly INavigationService _nav;
    private TrayIcon? _tray;

    /// <summary>
    /// Creates the tray controller.
    /// </summary>
    public TrayController(ISettingsService settings, SystemModel system, INavigationService nav)
    {
        _settings = settings;
        _system = system;
        _nav = nav;
        _system.SnapshotTaken += OnSnapshot;
    }

    /// <summary>
    /// Gets whether the tray icon is showing.
    /// </summary>
    public bool IsActive => _tray is not null;

    /// <summary>
    /// Creates or removes the icon to match the settings. Safe to call repeatedly.
    /// </summary>
    public void Apply()
    {
        if (_settings.Current.ShowInTray && _tray is null)
        {
            try
            {
                _tray = new TrayIcon(Path.Combine(AppContext.BaseDirectory, "Assets"));
                _tray.OpenRequested += () => _nav.ShowWindow();
                _tray.RunChecksRequested += async () =>
                {
                    _nav.ShowWindow("checks");
                    await _system.RunChecksAsync();
                };
                _tray.QuitRequested += _nav.Quit;
            }
            catch
            {
                _tray = null;
            }
            // no tray is better than no app
        }
        else if (!_settings.Current.ShowInTray && _tray is not null)
        {
            _tray.Dispose();
            _tray = null;
        }

        _system.SetBackgroundSampling(_tray is not null);
    }

    /// <summary>
    /// Shows a balloon from the tray icon. Returns false when there is no tray to carry it.
    /// </summary>
    public bool Balloon(string title, string message, bool warning = true)
    {
        if (_tray is null)
        {
            return false;
        }

        _tray.Balloon(title, message, warning);

        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _tray?.Dispose();
        _tray = null;
    }

    private void OnSnapshot(WinDoctor.Core.Diagnostics.HealthSnapshot snap, Severity verdict)
    {
        if (_tray is null)
        {
            return;
        }

        var (state, text) = verdict switch
        {
            Severity.Critical => (TrayState.Critical, Strings.Get("S_a126722ec0", "Needs attention")),
            Severity.Warn => (TrayState.Warn, Strings.Get("S_c2563b0ed7", "May feel slow")),
            _ => (TrayState.Ok, Strings.Get("S_80ea156e1b", "Healthy")),
        };
        _tray.Update(state, text);
    }
}
