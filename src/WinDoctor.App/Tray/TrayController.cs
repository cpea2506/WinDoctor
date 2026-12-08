using WinDoctor.App.ViewModels;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;

namespace WinDoctor.App.Tray;

/// <summary>Owns the tray icon: shows the health verdict, delivers nudges, and follows the settings toggles.</summary>
public sealed class TrayController
{
    private TrayIcon? _tray;
    private readonly NudgeTracker _nudges = new();

    public TrayController() => SystemModel.Instance.SnapshotTaken += OnSnapshot;

    public bool IsActive => _tray != null;

    /// <summary>Creates or removes the icon to match the settings. Safe to call repeatedly.</summary>
    public void Apply()
    {
        if (App.Settings.ShowInTray && _tray == null)
        {
            try
            {
                _tray = new TrayIcon(Path.Combine(AppContext.BaseDirectory, "Assets"));
                _tray.OpenRequested += () => App.MainWindow?.ShowAndActivate();
                _tray.RunChecksRequested += async () =>
                {
                    App.MainWindow?.ShowAndActivate("checks");
                    await SystemModel.Instance.RunChecksAsync();
                };
                _tray.QuitRequested += () => App.MainWindow?.Quit();
            }
            catch { _tray = null; } // no tray is better than no app
        }
        else if (!App.Settings.ShowInTray && _tray != null)
        {
            _tray.Dispose();
            _tray = null;
        }
        SystemModel.Instance.SetBackgroundSampling(_tray != null);
    }

    /// <summary>Shows a Windows notification through the tray icon. Returns false when there is no tray to carry it.</summary>
    public bool Notify(string title, string message, bool warning = true)
    {
        // A real Windows toast (with Scan and Open buttons) when the platform allows it; the tray balloon otherwise.
        if (Platform.Toasts.Show(title, message)) return true;
        if (_tray == null) return false;
        _tray.Balloon(title, message, warning);
        return true;
    }

    public void Dispose()
    {
        _tray?.Dispose();
        _tray = null;
    }

    private void OnSnapshot(HealthSnapshot snap, Severity verdict)
    {
        if (_tray == null) return;
        var (state, text) = verdict switch
        {
            Severity.Critical => (TrayState.Critical, Strings.Get("S_a126722ec0", "Needs attention")),
            Severity.Warn => (TrayState.Warn, Strings.Get("S_c2563b0ed7", "May feel slow")),
            _ => (TrayState.Ok, Strings.Get("S_80ea156e1b", "Healthy")),
        };
        _tray.Update(state, text);

        if (!App.Settings.Nudges) return;
        foreach (var n in _nudges.Observe(snap, DateTime.UtcNow))
            Notify(n.Title, n.Message);
    }
}
