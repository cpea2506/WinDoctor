namespace WinDoctor.Core.Settings;

/// <summary>
/// Where the window was last, in physical pixels.
/// </summary>
public sealed record WindowBounds(int X, int Y, int Width, int Height, bool Maximized);

/// <summary>
/// The usable area of a monitor, in physical pixels.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct WorkArea(int X, int Y, int Width, int Height);

/// <summary>
/// Rules for restoring the window to a sensible position.
/// </summary>
public static class WindowPlacement
{
    /// <summary>
    /// The smallest window width.
    /// </summary>
    public const int MinWidth = 640;

    /// <summary>
    /// The smallest window height.
    /// </summary>
    public const int MinHeight = 480;

    /// <summary>
    /// The saved bounds, pulled fully onto a monitor that still exists, or null when nothing sensible can be restored
    /// (no saved bounds, or the monitor is gone and the window would be off screen).
    /// </summary>
    public static WindowBounds? Fit(WindowBounds? saved, IReadOnlyList<WorkArea> areas, int minWidth = MinWidth, int minHeight = MinHeight)
    {
        if (saved is null || areas.Count == 0 || saved.Width < minWidth || saved.Height < minHeight)
        {
            return null;
        }
        // Use the monitor with the largest overlap; if the window is not on any monitor, give up and let the caller centre it.
        WorkArea? best = null; long bestArea = 0;

        foreach (var a in areas)
        {
            long w = Math.Min(saved.X + saved.Width, a.X + a.Width) - Math.Max(saved.X, a.X);
            long h = Math.Min(saved.Y + saved.Height, a.Y + a.Height) - Math.Max(saved.Y, a.Y);

            if (w > 0 && h > 0 && w * h > bestArea)
            {
                best = a;
                bestArea = w * h;
            }
        }

        if (best is not { } m)
        {
            return null;
        }

        int width = Math.Min(saved.Width, m.Width), height = Math.Min(saved.Height, m.Height);
        var x = Math.Clamp(saved.X, m.X, m.X + m.Width - width);
        var y = Math.Clamp(saved.Y, m.Y, m.Y + m.Height - height);

        return new WindowBounds(x, y, width, height, saved.Maximized);
    }
}
