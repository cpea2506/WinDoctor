namespace WinDoctor.Core.Restore;

/// <summary>
/// The text of a restore point's description. Only plain text is allowed, because it goes into an elevated command.
/// </summary>
public readonly record struct RestorePointDescription
{
    /// <summary>
    /// The maximum length of a description.
    /// </summary>
    public const int MaxLength = 100;

    /// <summary>
    /// Creates a description from a valid value.
    /// </summary>
    public RestorePointDescription(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!IsValid(value))
        {
            throw new ArgumentException("Not a plain-text description.", nameof(value));
        }

        Value = value;
    }

    /// <summary>
    /// Gets the description text.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Tries to create a description from text.
    /// </summary>
    public static bool TryCreate(string? text, out RestorePointDescription description)
    {
        if (text is not null && IsValid(text))
        {
            description = new RestorePointDescription(text);

            return true;
        }

        description = default;

        return false;
    }

    /// <summary>
    /// Returns the description text.
    /// </summary>
    public override string ToString() => Value ?? "";

    private static bool IsValid(string text) =>
        text.Length is > 0 and <= MaxLength && text.All(ch => char.IsLetterOrDigit(ch) || " .-_:()".Contains(ch));
}
