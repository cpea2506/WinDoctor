namespace WinDoctor.Services;

/// <summary>
/// Moving around the app, and showing the window. Pages use this instead of reaching into the main window.
/// </summary>
public interface INavigationService
{
    /// <summary>
    /// Opens a page or a tab inside one by key (see <see cref="NavMap"/>), for example "checks" or "duplicates".
    /// </summary>
    void Go(string key);

    /// <summary>
    /// Goes back to the previous page.
    /// </summary>
    void GoBack();

    /// <summary>
    /// Whether there is a previous page to go back to.
    /// </summary>
    bool CanGoBack { get; }

    /// <summary>
    /// Brings the window to the front (restoring it from the notification area) and optionally opens a destination.
    /// </summary>
    void ShowWindow(string? key = null);

    /// <summary>
    /// Closes the app.
    /// </summary>
    void Quit();
}
