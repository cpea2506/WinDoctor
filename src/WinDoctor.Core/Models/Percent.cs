using System.Globalization;

namespace WinDoctor.Core.Models;

/// <summary>
/// A whole number from 0 to 100, such as the health score. The range is checked once, when the value is made.
/// </summary>
public readonly record struct Percent
{
    /// <summary>
    /// Creates a percentage from a whole number.
    /// </summary>
    public Percent(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
        Value = value;
    }

    /// <summary>
    /// The percentage value.
    /// </summary>
    public int Value { get; }

    /// <summary>
    /// Pulls any number into the 0 to 100 range instead of rejecting it.
    /// </summary>
    public static Percent Clamp(int value) => new(Math.Clamp(value, 0, 100));

    /// <summary>
    /// Returns the value as text.
    /// </summary>
    public override string ToString() => Value.ToString(CultureInfo.CurrentCulture);
}
