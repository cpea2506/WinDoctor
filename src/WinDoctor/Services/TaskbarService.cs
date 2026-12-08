namespace WinDoctor.Services;

/// <summary>
/// The taskbar button: busy while a scan runs, and a small badge when something needs attention.
/// </summary>
public interface ITaskbarService
{
    void SetBusy(bool busy);
    void SetBadge(string? iconFileName, string description);
}

public sealed class TaskbarService : ITaskbarService
{
    public void SetBusy(bool busy) => TaskbarButton.SetBusy(busy);

    public void SetBadge(string? iconFileName, string description) => TaskbarButton.SetBadge(iconFileName, description);
}
