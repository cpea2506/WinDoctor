namespace WinDoctor.Services;

/// <summary>
/// The shell actions on a file or folder: show it in Explorer, copy its path, open Properties.
/// </summary>
public interface IShellActions
{
    /// <summary>
    /// Opens the folder that contains a path in File Explorer.
    /// </summary>
    void OpenLocation(string? path);

    /// <summary>
    /// Copies text to the clipboard.
    /// </summary>
    void Copy(string? text);

    /// <summary>
    /// Shows the Windows properties dialog for a path.
    /// </summary>
    void ShowProperties(string? path);

    /// <summary>
    /// Starts a program directly (no shell), for example an app's own uninstaller.
    /// </summary>
    void Launch(string file, string arguments);
}

/// <summary>
/// Default shell actions implementation backed by the Windows shell.
/// </summary>
public sealed class ShellActionsService : IShellActions
{
    /// <inheritdoc/>
    public void OpenLocation(string? path) => ShellActions.OpenLocation(path);

    /// <inheritdoc/>
    public void Copy(string? text) => ShellActions.Copy(text);

    /// <inheritdoc/>
    public void ShowProperties(string? path) => ShellActions.ShowProperties(path);

    /// <summary>
    /// Starts a program with the given arguments.
    /// </summary>
    public void Launch(string file, string arguments) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments) { UseShellExecute = true });
}
