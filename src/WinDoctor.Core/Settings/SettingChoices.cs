namespace WinDoctor.Core.Settings;

/// <summary>
/// The fixed lists behind the Settings combo boxes, in display order, and how a saved value maps to a position.
/// </summary>
public static class SettingChoices
{
    /// <summary>
    /// The theme choices.
    /// </summary>
    public static readonly IReadOnlyList<string> Themes = ["System", "Light", "Dark"];

    /// <summary>
    /// The scan schedule choices.
    /// </summary>
    public static readonly IReadOnlyList<string> Schedules = ["Off", "Daily", "Weekly"];

    /// <summary>
    /// Position of a saved value in its list; an unknown or missing value falls back to the first entry.
    /// </summary>
    public static int IndexOf(IReadOnlyList<string> choices, string? value)
    {
        for (var i = 0; i < choices.Count; i++)
        {
            if (choices[i].Equals(value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>
    /// Returns the choice at an index, or a default when the index is out of range.
    /// </summary>
    public static string At(IReadOnlyList<string> choices, int index) =>
        index >= 0 && index < choices.Count ? choices[index] : choices[0];
}
