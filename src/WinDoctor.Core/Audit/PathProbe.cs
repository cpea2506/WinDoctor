namespace WinDoctor.Core.Audit;

/// <summary>
/// What a check of a file path found. Anything that is not a clear answer is <see cref="Unknown"/>, never <see cref="Missing"/>.
/// </summary>
public enum PathState
{
    /// <summary>
    /// The file or folder exists.
    /// </summary>
    Present,

    /// <summary>
    /// The file or folder is verifiably not there.
    /// </summary>
    Missing,

    /// <summary>
    /// The state could not be established (access error, removable or network drive, unusual path).
    /// </summary>
    Unknown,
}

/// <summary>
/// Checks whether a program path really is missing. Fails closed: "missing" is only answered for a normal path on a ready fixed drive
/// when Windows itself says the file or its folder does not exist, never because of an access error.
/// </summary>
public static class PathProbe
{
    private static readonly char[] Forbidden = ['*', '?', '<', '>', '|', '"'];

    /// <summary>
    /// Returns the state of the path after expanding environment variables.
    /// </summary>
    public static PathState Check(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(path.Trim());

            if (expanded.Length == 0 || expanded.IndexOfAny(Forbidden) >= 0 || !Path.IsPathRooted(expanded) || expanded.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return PathState.Unknown;
            }

            var full = Path.GetFullPath(expanded);
            var root = Path.GetPathRoot(full);

            if (string.IsNullOrEmpty(root))
            {
                return PathState.Unknown;
            }

            var drive = new DriveInfo(root);

            if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
            {
                return PathState.Unknown;
            }

            _ = File.GetAttributes(full);

            return PathState.Present;
        }
        catch (FileNotFoundException)
        {
            return PathState.Missing;
        }
        catch (DirectoryNotFoundException)
        {
            return PathState.Missing;
        }
        catch
        {
            return PathState.Unknown;
        }
    }
}
