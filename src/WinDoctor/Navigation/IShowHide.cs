namespace WinDoctor.Navigation;

/// <summary>
/// Sections stay alive when you switch away (so scroll position and the open tab are remembered).
/// Pages that do live work, such as sampling, implement this to pause while hidden and resume when shown.
/// </summary>
public interface IShowHide
{
    /// <summary>
    /// Called when the page becomes visible.
    /// </summary>
    void OnShown();

    /// <summary>
    /// Called when the page is hidden.
    /// </summary>
    void OnHidden();
}
