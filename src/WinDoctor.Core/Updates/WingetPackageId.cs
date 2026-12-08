using System.Text.RegularExpressions;

namespace WinDoctor.Core.Updates;

/// <summary>
/// A winget package id. Ids are passed to a process, so only plain id characters are accepted, and that is checked once, here.
/// </summary>
public readonly partial record struct WingetPackageId
{
    /// <summary>
    /// Creates an id from a validated value.
    /// </summary>
    public WingetPackageId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!IdRegex().IsMatch(value))
        {
            throw new ArgumentException("Not a plain winget package id.", nameof(value));
        }

        Value = value;
    }

    /// <summary>
    /// The id text. It is null only for <c>default</c>, which is never produced by parsing.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Tries to create an id from text and returns whether it was valid.
    /// </summary>
    public static bool TryCreate(string? text, out WingetPackageId id)
    {
        if (text is not null && IdRegex().IsMatch(text))
        {
            id = new WingetPackageId(text);

            return true;
        }

        id = default;

        return false;
    }

    /// <summary>
    /// Returns the id as text.
    /// </summary>
    public override string ToString() => Value ?? "";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{0,127}$")]
    private static partial Regex IdRegex();
}
