using CommunityToolkit.Mvvm.ComponentModel;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.Features.Review;

/// <summary>
/// One row the user can tick. Payload carries the thing to act on.
/// </summary>
public sealed partial class ReviewRow : ObservableObject
{
    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>
    /// Gets or sets the id UI tests and screen readers use for the row ("ReviewRow_1" and so on). Assigned when a scan finishes.
    /// </summary>
    public string AutomationId { get; set; } = "";

    /// <summary>
    /// Gets the main text of the row.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Gets the secondary text of the row.
    /// </summary>
    public required string Detail { get; init; }

    /// <summary>
    /// Gets the size in bytes.
    /// </summary>
    public required long Bytes { get; init; }

    /// <summary>
    /// Gets the file system path, if any.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Gets whether the row can be selected.
    /// </summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>
    /// Gets the source object the row was built from.
    /// </summary>
    public object? Payload { get; init; }

    /// <summary>
    /// Shown instead of the size when set (for example "1.2 -> 1.3" for an app update).
    /// </summary>
    public string? ValueText { get; init; }

    /// <summary>
    /// Gets the size as display text.
    /// </summary>
    public string SizeText => ValueText ?? FileSize.Format(Bytes);

    /// <summary>
    /// Gets whether the row has a path.
    /// </summary>
    public bool HasPath => Path is not null;
}
