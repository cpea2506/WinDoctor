namespace WinDoctor.Services;

/// <summary>
/// The shell actions on a file or folder: show it in Explorer, copy its path, open Properties.
/// </summary>
public interface IShellActions
{
    void OpenLocation(string? path);
    void Copy(string? text);
    void ShowProperties(string? path);

    /// <summary>
    /// Starts a program directly (no shell), for example an app's own uninstaller.
    /// </summary>
    void Launch(string file, string arguments);
}

public sealed class ShellActionsService : IShellActions
{
    public void OpenLocation(string? path) => ShellActions.OpenLocation(path);
    public void Copy(string? text) => ShellActions.Copy(text);
    public void ShowProperties(string? path) => ShellActions.ShowProperties(path);

    public void Launch(string file, string arguments) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments) { UseShellExecute = true });
}
