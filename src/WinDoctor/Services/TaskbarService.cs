namespace WinDoctor.Services;

/// <summary>
/// The taskbar button: busy while a scan runs, and a small badge when something needs attention.
/// </summary>
public interface ITaskbarService
{
    /// <summary>
    /// Shows or clears the busy indicator on the taskbar button.
    /// </summary>
    void SetBusy(bool busy);

    /// <summary>
    /// Shows or clears a badge on the taskbar button.
    /// </summary>
    void SetBadge(string? iconFileName, string description);
}

/// <summary>
/// Updates the taskbar button.
/// </summary>
public sealed class TaskbarService : ITaskbarService
{
    /// <inheritdoc/>
    public void SetBusy(bool busy) => TaskbarButton.SetBusy(busy);

    /// <inheritdoc/>
    public void SetBadge(string? iconFileName, string description) => TaskbarButton.SetBadge(iconFileName, description);
}
