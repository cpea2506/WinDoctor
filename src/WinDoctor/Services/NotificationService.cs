namespace WinDoctor.Services;

/// <summary>
/// Tells the user something important: a Windows toast when the platform allows it, otherwise the tray balloon.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Returns false when neither a toast nor the tray could carry it (the caller then shows something in the window).
    /// </summary>
    bool Notify(string title, string message, bool warning = true);
}

/// <summary>
/// Shows notifications through the tray icon.
/// </summary>
public sealed class NotificationService(TrayController tray) : INotificationService
{
    /// <summary>
    /// Shows a notification and returns whether it was shown.
    /// </summary>
    public bool Notify(string title, string message, bool warning = true) =>
        Toasts.Show(title, message) || tray.Balloon(title, message, warning);
}
