namespace WinDoctor.Core.Restore;

/// <summary>
/// The text of a restore point's description. Only plain text is allowed, because it goes into an elevated command.
/// </summary>
public readonly record struct RestorePointDescription
{
    public const int MaxLength = 100;

    public RestorePointDescription(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (!IsValid(value))
        {
            throw new ArgumentException("Not a plain-text description.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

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

    public override string ToString() => Value ?? "";

    private static bool IsValid(string text) =>
        text.Length is > 0 and <= MaxLength && text.All(ch => char.IsLetterOrDigit(ch) || " .-_:()".Contains(ch));
}
