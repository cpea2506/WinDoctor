namespace WinDoctor.Core.Reports;

/// <summary>
/// Saves report files under Documents\WinDoctor Reports with a timestamped name.
/// </summary>
public static class ReportStore
{
    public static string DefaultFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WinDoctor Reports");

    public static string FileNameFor(DateTime now, string extension) => $"WinDoctor-{now:yyyyMMdd-HHmmss}.{extension.TrimStart('.')}";

    /// <summary>
    /// Writes the content and returns the full path. Throws on failure so the caller can tell the user why.
    /// </summary>
    public static string Save(string content, string extension, DateTime now, string? folder = null)
    {
        var dir = folder ?? DefaultFolder;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, FileNameFor(now, extension));
        File.WriteAllText(path, content);

        return path;
    }
}
