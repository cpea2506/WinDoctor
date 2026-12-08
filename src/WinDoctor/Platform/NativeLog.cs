namespace WinDoctor.Platform;

/// <summary>
/// Tiny diagnostic log for the native integrations (toasts, jump list, taskbar), so a silent failure can be explained.
/// </summary>
public static class NativeLog
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinDoctor", "native.log");

    /// <summary>
    /// Appends a line to the log; never throws.
    /// </summary>
    public static void Write(string what, Exception? ex = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 64 * 1024)
            {
                File.Delete(FilePath);
            }

            File.AppendAllText(FilePath, $"{DateTime.Now:s} {what}{(ex is not null ? " :: " + ex.GetType().Name + " " + ex.Message : "")}{Environment.NewLine}");
        }
        catch
        {
        }
    }
}
